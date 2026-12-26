using Microsoft.Extensions.DependencyInjection;
using NexusCRM.Infrastructure.Persistence;
using Npgsql;

namespace NexusCRM.Tests.Integration;

/// <summary>Managed databases offer an owner that is not a superuser. It has to be able to set up the runtime account.</summary>
public class RuntimeRoleTests(ApiFixture api) : IAsyncLifetime
{
    private DatabaseMigrator Migrator => api.Services.GetRequiredService<DatabaseMigrator>();

    public async ValueTask InitializeAsync() => await api.StartAsync();

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task An_owner_without_superuser_rights_creates_the_account_and_later_changes_its_password()
    {
        await ExecuteAsync("CREATE ROLE managed_owner LOGIN CREATEROLE PASSWORD 'owner'");
        var owner = As("managed_owner", "owner");

        await Migrator.EnsureRuntimeRoleAsync(owner, As("managed_app", "fir'st"), CancellationToken.None);
        await SignInAsync(As("managed_app", "fir'st"));

        await Migrator.EnsureRuntimeRoleAsync(owner, As("managed_app", "second"), CancellationToken.None);
        await SignInAsync(As("managed_app", "second"));
        await Assert.ThrowsAsync<PostgresException>(() => SignInAsync(As("managed_app", "fir'st")));
    }

    [Fact]
    public async Task An_account_that_could_read_every_organization_is_refused()
    {
        await ExecuteAsync("CREATE ROLE too_powerful LOGIN BYPASSRLS PASSWORD 'x'");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Migrator.EnsureRuntimeRoleAsync(api.OwnerConnection, As("too_powerful", "x"), CancellationToken.None));
    }

    private string As(string user, string password) => new NpgsqlConnectionStringBuilder(api.OwnerConnection)
    {
        Username = user,
        Password = password,
        Pooling = false
    }.ConnectionString;

    private static async Task SignInAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(api.OwnerConnection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
