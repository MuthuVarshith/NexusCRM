using Microsoft.EntityFrameworkCore.Migrations;
using RLS = NexusCRM.Infrastructure.Persistence.RowLevelSecurity;

#nullable disable

namespace NexusCRM.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225225022_RowLevelSecurity : Migration
{
    private static readonly string[] Tables =
    [
        "role_permission_overrides",
        "teams",
        "team_members",
        "leads",
        "companies",
        "contacts",
        "tags",
        "contact_tags",
        "pipelines",
        "pipeline_stages",
        "deals",
        "deal_stage_history",
        "activities",
        "notes",
        "tasks",
        "workflows",
        "workflow_executions",
        "notifications",
        "audit_logs"
    ];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        RLS.CreateTenantFunction(migrationBuilder);
        RLS.Enable(migrationBuilder, Tables);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var table in Tables)
            migrationBuilder.Sql($"DROP POLICY tenant_isolation ON {table}; ALTER TABLE {table} DISABLE ROW LEVEL SECURITY;");
        migrationBuilder.Sql("DROP FUNCTION app_current_tenant();");
    }
}
