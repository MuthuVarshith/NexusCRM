using NexusCRM.Application.Common;
using NexusCRM.Infrastructure.Persistence;
using NexusCRM.Infrastructure.Seeding;

namespace NexusCRM.API.Setup;

/// <summary>One-off tasks, run as <c>dotnet NexusCRM.API.dll &lt;command&gt;</c> instead of starting the web server.</summary>
public static class Commands
{
    public static async Task<bool> TryRunCommandAsync(this WebApplication app, string command)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        switch (command)
        {
            case "migrate":
                await app.Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(
                    app.Configuration.GetConnectionString("Migrations")
                        ?? throw new InvalidOperationException("ConnectionStrings:Migrations is not configured."),
                    app.Configuration.GetConnectionString("Database")!, CancellationToken.None);
                return true;

            case "seed-demo":
                if (app.Environment.IsProduction())
                    throw new InvalidOperationException("Demo data is not available in production.");
                var tenantId = Guid.CreateVersion7();
                var created = await app.Services.GetRequiredService<ITenantScopeRunner>().RunAsync(tenantId, null,
                    services => services.GetRequiredService<DemoDataSeeder>().SeedAsync(tenantId, CancellationToken.None));
                logger.LogInformation(created
                    ? "Demo data created. Sign in as maya@larkspur.example with the password in DemoDataSeeder.cs"
                    : "Demo data already exists");
                return true;

            default:
                // Anything else is a host option such as --urls.
                return false;
        }
    }
}
