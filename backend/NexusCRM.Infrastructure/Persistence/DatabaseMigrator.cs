using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexusCRM.Application.Common;
using Npgsql;

namespace NexusCRM.Infrastructure.Persistence;

/// <summary>
/// Applies migrations with the owner account, then grants the runtime account exactly what it needs. The runtime
/// account does not own tables and cannot bypass row-level security.
/// </summary>
public class DatabaseMigrator(ILogger<DatabaseMigrator> logger)
{
    public async Task MigrateAsync(string ownerConnection, string runtimeConnection, CancellationToken ct)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        PersistenceSetup.Configure(options, ownerConnection);
        await using var db = new AppDbContext(options.Options, new WorkContext());

        var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        logger.LogInformation("Applying {Count} migrations: {Migrations}", pending.Count, pending);
        await db.Database.MigrateAsync(ct);

        var role = new NpgsqlConnectionStringBuilder(runtimeConnection).Username
            ?? throw new InvalidOperationException("The runtime connection string has no user name.");
        var quoted = "\"" + role.Replace("\"", "\"\"") + "\"";
#pragma warning disable EF1002 // The role name comes from our own configuration and is quoted above.
        await db.Database.ExecuteSqlRawAsync($"""
            GRANT USAGE ON SCHEMA public TO {quoted};
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO {quoted};
            GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO {quoted};
            REVOKE UPDATE, DELETE ON audit_logs FROM {quoted};
            REVOKE INSERT, UPDATE, DELETE ON "__EFMigrationsHistory" FROM {quoted};
            """, ct);
#pragma warning restore EF1002
        logger.LogInformation("The database is up to date");
    }
}
