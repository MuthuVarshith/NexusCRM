using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NexusCRM.Application.Common;
using NexusCRM.Infrastructure.Jobs;
using NexusCRM.Infrastructure.Persistence;
using NexusCRM.Tests.Integration;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(ApiFixture))]

namespace NexusCRM.Tests.Integration;

/// <summary>
/// The real API on a real PostgreSQL 19, shared by all integration tests. The API connects as the restricted
/// runtime role, exactly as in production, so row-level security is active. Tests stay independent by creating
/// their own organizations.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>
{
    private const string RuntimeRole = "nexuscrm_app";
    private readonly Lazy<PostgreSqlContainer> _postgres = new(() => new PostgreSqlBuilder("postgres:19").Build());
    private readonly Lazy<Task> _start;

    public ApiFixture() => _start = new Lazy<Task>(StartDatabaseAsync);

    public ConcurrentQueue<SentEmail> Emails { get; } = new();
    public string OwnerConnection => _postgres.Value.GetConnectionString();
    public string RuntimeConnection =>
        new NpgsqlConnectionStringBuilder(OwnerConnection) { Username = RuntimeRole, Password = "runtime" }.ConnectionString;

    /// <summary>Starts the database once, for the first integration test, so that unit tests run without Docker.</summary>
    public Task StartAsync() => _start.Value;

    private async Task StartDatabaseAsync()
    {
        await _postgres.Value.StartAsync();
        await using (var connection = new NpgsqlConnection(OwnerConnection))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE ROLE {RuntimeRole} LOGIN NOSUPERUSER NOBYPASSRLS PASSWORD 'runtime'", connection);
            await command.ExecuteNonQueryAsync();
        }
        await Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(OwnerConnection, RuntimeConnection, CancellationToken.None);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", RuntimeConnection);
        builder.UseSetting("Jobs:Enabled", "false");
        builder.UseSetting("Security:RequireSecureCookies", "false");
        builder.UseSetting("Security:AuthRequestsPerMinute", "100000");
        builder.UseSetting("Security:RequestsPerMinute", "100000");
        builder.UseSetting("App:PublicUrl", "https://crm.test");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Error");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(new CapturingEmailSender(Emails));
        });
    }

    public ApiClient NewClient() => new(CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true
    }), this);

    /// <summary>Runs the background work until nothing is left for this organization.</summary>
    public async Task RunJobsAsync(Guid tenantId)
    {
        await Services.GetRequiredService<TaskAlertProcessor>().RunAsync(CancellationToken.None);
        for (var i = 0; i < 200; i++)
        {
            await Services.GetRequiredService<OutboxProcessor>().RunAsync(CancellationToken.None);
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // Another test may be handling our events at this moment, so check instead of assuming.
            if (!await db.OutboxEvents.AnyAsync(e => e.TenantId == tenantId && e.ProcessedAt == null)) return;
            await Task.Delay(25);
        }
        throw new TimeoutException("Events were not processed.");
    }

    /// <summary>Waits for an email that the application queued, and returns the link in it.</summary>
    public async Task<Uri> EmailLinkAsync(string to, string pathPrefix)
    {
        for (var i = 0; i < 200; i++)
        {
            await Services.GetRequiredService<EmailProcessor>().RunAsync(CancellationToken.None);
            var email = Emails.LastOrDefault(e => e.To == to && e.Body.Contains(pathPrefix));
            if (email is not null)
            {
                var start = email.Body.IndexOf("href=\"", StringComparison.Ordinal) + 6;
                return new Uri(System.Net.WebUtility.HtmlDecode(email.Body[start..email.Body.IndexOf('"', start)]));
            }
            await Task.Delay(25);
        }
        throw new TimeoutException($"No email with {pathPrefix} was sent to {to}.");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_postgres.IsValueCreated) await _postgres.Value.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private sealed class CapturingEmailSender(ConcurrentQueue<SentEmail> emails) : IEmailSender
    {
        public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
        {
            emails.Enqueue(new SentEmail(to, subject, htmlBody));
            return Task.CompletedTask;
        }
    }
}

public record SentEmail(string To, string Subject, string Body);

public abstract class IntegrationTest(ApiFixture fixture) : IAsyncLifetime
{
    protected ApiFixture Api { get; } = fixture;

    public async ValueTask InitializeAsync() => await Api.StartAsync();

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
