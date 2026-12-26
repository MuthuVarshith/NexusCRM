using NexusCRM.Application.Common;
using NexusCRM.Infrastructure.Persistence;
using NexusCRM.Infrastructure.Seeding;
using Npgsql;

namespace NexusCRM.API.Setup;

/// <summary>
/// Runs everything as one container with one database address, for free hosting without jobs, Redis or a mail server.
/// Switched on with <c>HostedDemo__Enabled=true</c>. It trades safety for simplicity: the process knows the owner
/// account and signs strangers in to demo data. Real installations use the separate containers instead.
/// </summary>
public static class HostedDemo
{
    private const string RuntimeRole = "nexuscrm_app";

    public static bool IsHostedDemo(this IConfiguration configuration) => configuration.GetValue<bool>("HostedDemo:Enabled");

    /// <summary>Derives the settings the application needs from what a hosting provider offers.</summary>
    public static void AddHostedDemo(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        if (!configuration.IsHostedDemo()) return;

        var owner = ParseDatabaseUrl(Required("DATABASE_OWNER_URL"));
        var runtime = new NpgsqlConnectionStringBuilder(owner.ConnectionString)
        {
            Username = RuntimeRole,
            Password = Required("APP_DB_PASSWORD"),
            MaxPoolSize = 20
        };
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Migrations"] = owner.ConnectionString,
            ["ConnectionStrings:Database"] = runtime.ConnectionString,
            ["App:PublicUrl"] = configuration["App:PublicUrl"] ?? configuration["RENDER_EXTERNAL_URL"]
        });

        string Required(string name) => configuration[name] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"{name} is required for the hosted demo.");
    }

    /// <summary>
    /// The provider ends HTTPS in front of the container. Secure cookies need the original scheme, and the public address
    /// states it reliably, whatever the provider's proxies forward.
    /// </summary>
    public static void UseHostedDemoScheme(this WebApplication app)
    {
        if (!app.Configuration.IsHostedDemo()
            || !Uri.TryCreate(app.Configuration["App:PublicUrl"], UriKind.Absolute, out var url)) return;
        app.Use((context, next) =>
        {
            context.Request.Scheme = url.Scheme;
            return next();
        });
    }

    /// <summary>Free plans have no separate release step, so the only instance prepares the database itself.</summary>
    public static async Task PrepareHostedDemoAsync(this WebApplication app)
    {
        if (!app.Configuration.IsHostedDemo()) return;
        var migrator = app.Services.GetRequiredService<DatabaseMigrator>();
        var (owner, runtime) = (app.Configuration.GetConnectionString("Migrations")!, app.Configuration.GetConnectionString("Database")!);
        await migrator.EnsureRuntimeRoleAsync(owner, runtime, CancellationToken.None);
        await migrator.MigrateAsync(owner, runtime, CancellationToken.None);

        var tenantId = Guid.CreateVersion7();
        await app.Services.GetRequiredService<ITenantScopeRunner>().RunAsync(tenantId, null,
            services => services.GetRequiredService<DemoDataSeeder>().SeedAsync(tenantId, CancellationToken.None));
    }

    /// <summary>Turns <c>postgresql://user:password@host/database?...</c> into Npgsql settings.</summary>
    public static NpgsqlConnectionStringBuilder ParseDatabaseUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("postgres" or "postgresql")
            || uri.UserInfo.Split(':', 2) is not [var user, var password])
            throw new InvalidOperationException("DATABASE_OWNER_URL must look like postgresql://user:password@host/database.");

        // Neon's "-pooler" address shares connections between transactions, which would break the tenant setting that
        // row-level security depends on. The same name without the suffix is the direct address.
        var labels = uri.Host.Split('.');
        if (labels[0].EndsWith("-pooler", StringComparison.Ordinal)) labels[0] = labels[0][..^"-pooler".Length];

        // Over the internet the certificate must be valid. A name without a domain is inside the provider's private
        // network, where Render encrypts with a certificate it signed itself.
        var encryption = uri.Query.Contains("sslmode=disable", StringComparison.OrdinalIgnoreCase) ? SslMode.Disable
            : labels.Length == 1 ? SslMode.Require
            : SslMode.VerifyFull;
        return new NpgsqlConnectionStringBuilder
        {
            Host = string.Join('.', labels),
            Port = uri.IsDefaultPort || uri.Port < 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(user),
            Password = Uri.UnescapeDataString(password),
            SslMode = encryption
        };
    }
}
