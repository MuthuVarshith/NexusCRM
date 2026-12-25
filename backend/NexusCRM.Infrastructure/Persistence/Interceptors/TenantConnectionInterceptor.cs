using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NexusCRM.Application.Common;

namespace NexusCRM.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Tells PostgreSQL which organization the connection works for; the row-level security policies read this setting.
/// It is written every time a connection leaves the pool, including an empty value when there is no organization,
/// so nothing depends on how the previous user of the connection left it.
/// </summary>
public class TenantConnectionInterceptor(WorkContext work) : DbConnectionInterceptor
{
    public override async Task ConnectionOpenedAsync(
        DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command.ExecuteNonQuery();
    }

    private DbCommand CreateCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.tenant_id', @tenant, false)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "tenant";
        parameter.Value = work.TenantId?.ToString() ?? "";
        command.Parameters.Add(parameter);
        return command;
    }
}
