using Microsoft.EntityFrameworkCore.Migrations;

namespace NexusCRM.Infrastructure.Persistence;

/// <summary>SQL for the PostgreSQL row-level security layer. Call <see cref="Enable"/> for every new tenant-owned table.</summary>
public static class RowLevelSecurity
{
    /// <summary>
    /// Tables with a tenant_id that have no policy, because they are read before an organization is known (sign-in,
    /// organization switching, opening an invitation) or by the background dispatcher. They hold no CRM data.
    /// A test fails if any other table is missing a policy.
    /// </summary>
    public static readonly string[] Exempt = ["tenant_memberships", "invitations", "outbox_events"];

    public static void CreateTenantFunction(MigrationBuilder migration) => migration.Sql("""
        CREATE FUNCTION app_current_tenant() RETURNS uuid LANGUAGE sql STABLE PARALLEL SAFE AS
        $$ SELECT nullif(current_setting('app.tenant_id', true), '')::uuid $$;
        """);

    public static void Enable(MigrationBuilder migration, params string[] tables)
    {
        foreach (var table in tables)
        {
            // The scalar subquery is evaluated once per statement instead of once per row.
            // FORCE applies the policy to the table owner as well.
            migration.Sql($"""
                ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;
                ALTER TABLE {table} FORCE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON {table}
                    USING (tenant_id = (SELECT app_current_tenant()))
                    WITH CHECK (tenant_id = (SELECT app_current_tenant()));
                """);
        }
    }
}
