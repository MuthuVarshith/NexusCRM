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
    /// <summary>
    /// Creates the runtime account, or gives it the configured password. Compose does this when the database is created;
    /// managed databases have no such step.
    /// </summary>
    public async Task EnsureRuntimeRoleAsync(string ownerConnection, string runtimeConnection, CancellationToken ct)
    {
        var runtime = new NpgsqlConnectionStringBuilder(runtimeConnection);
        await using var connection = new NpgsqlConnection(ownerConnection);
        await connection.OpenAsync(ct);

        if (!await CanSignInAsync(runtimeConnection, ct))
        {
            await using var describe = new NpgsqlCommand("""
                SELECT format(CASE WHEN EXISTS (SELECT FROM pg_roles WHERE rolname = @name)
                    THEN 'ALTER ROLE %I PASSWORD %L' ELSE 'CREATE ROLE %I LOGIN PASSWORD %L' END, @name, @password)
                """, connection);
            describe.Parameters.AddWithValue("name", runtime.Username!);
            describe.Parameters.AddWithValue("password", runtime.Password!);
            var statement = (string)(await describe.ExecuteScalarAsync(ct))!;
#pragma warning disable CA2100 // PostgreSQL's format() quoted both values.
            await using var apply = new NpgsqlCommand(statement, connection);
#pragma warning restore CA2100
            await apply.ExecuteNonQueryAsync(ct);
        }

        await using var check = new NpgsqlCommand("SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname = @name", connection);
        check.Parameters.AddWithValue("name", runtime.Username!);
        if (await check.ExecuteScalarAsync(ct) is true)
            throw new InvalidOperationException($"The account {runtime.Username} can bypass row-level security.");
    }

    private static async Task<bool> CanSignInAsync(string connectionString, CancellationToken ct)
    {
        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(ct);
            return true;
        }
        catch (PostgresException error) when (error.SqlState.StartsWith("28", StringComparison.Ordinal))
        {
            return false; // Unknown account or wrong password.
        }
    }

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
