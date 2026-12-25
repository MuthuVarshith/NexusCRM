using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NexusCRM.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225224953_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

        migrationBuilder.CreateTable(
            name: "data_protection_keys",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                friendly_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                xml = table.Column<string>(type: "text", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_data_protection_keys", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "email_messages",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                to = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                html_body = table.Column<string>(type: "text", maxLength: 300, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                attempts = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_email_messages", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "outbox_events",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                record_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                record_id = table.Column<Guid>(type: "uuid", nullable: false),
                actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                depth = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                attempts = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_outbox_events", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "tenants",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                industry = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                website = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                time_zone = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tenants", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                job_title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                security_stamp = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                concurrency_stamp = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                phone_number = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                access_failed_count = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_users", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "pipelines",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                is_default = table.Column<bool>(type: "boolean", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pipelines", x => x.id);
                table.UniqueConstraint("ak_pipelines_tenant_id_id", x => new { x.tenant_id, x.id });
                table.ForeignKey(
                    name: "fk_pipelines_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "role_permission_overrides",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                permission = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                is_granted = table.Column<bool>(type: "boolean", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_role_permission_overrides", x => x.id);
                table.UniqueConstraint("ak_role_permission_overrides_tenant_id_id", x => new { x.tenant_id, x.id });
                table.ForeignKey(
                    name: "fk_role_permission_overrides_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tags",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tags", x => x.id);
                table.UniqueConstraint("ak_tags_tenant_id_id", x => new { x.tenant_id, x.id });
                table.ForeignKey(
                    name: "fk_tags_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "teams",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_teams", x => x.id);
                table.UniqueConstraint("ak_teams_tenant_id_id", x => new { x.tenant_id, x.id });
                table.ForeignKey(
                    name: "fk_teams_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "audit_logs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                entity_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                metadata = table.Column<string>(type: "jsonb", maxLength: 300, nullable: true),
                correlation_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_logs", x => x.id);
                table.ForeignKey(
                    name: "fk_audit_logs_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_audit_logs_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "invitations",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                email = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                invited_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invitations", x => x.id);
                table.ForeignKey(
                    name: "fk_invitations_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_invitations_users_invited_by_id",
                    column: x => x.invited_by_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tenant_memberships",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tenant_memberships", x => x.id);
                table.UniqueConstraint("ak_memberships_tenant_id_user_id", x => new { x.tenant_id, x.user_id });
                table.ForeignKey(
                    name: "fk_tenant_memberships_asp_net_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tenant_memberships_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "user_claims",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                claim_type = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                claim_value = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_claims", x => x.id);
                table.ForeignKey(
                    name: "fk_user_claims_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "user_logins",
            columns: table => new
            {
                login_provider = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                provider_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                provider_display_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                user_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_logins", x => new { x.login_provider, x.provider_key });
                table.ForeignKey(
                    name: "fk_user_logins_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "user_sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                active_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ip_address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                user_agent = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_sessions", x => x.id);
                table.ForeignKey(
                    name: "fk_user_sessions_tenants_active_tenant_id",
                    column: x => x.active_tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_user_sessions_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "user_tokens",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                login_provider = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                value = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_tokens", x => new { x.user_id, x.login_provider, x.name });
                table.ForeignKey(
                    name: "fk_user_tokens_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "pipeline_stages",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                probability = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pipeline_stages", x => x.id);
                table.UniqueConstraint("ak_pipeline_stages_tenant_id_id", x => new { x.tenant_id, x.id });
                table.CheckConstraint("ck_pipeline_stages_probability", "probability BETWEEN 0 AND 100");
                table.ForeignKey(
                    name: "fk_pipeline_stages_pipelines_tenant_id_pipeline_id",
                    columns: x => new { x.tenant_id, x.pipeline_id },
                    principalTable: "pipelines",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_pipeline_stages_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "companies",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                website = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                industry = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                employee_count = table.Column<int>(type: "integer", nullable: true),
                annual_revenue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                phone = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                email = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                owner_id = table.Column<Guid>(type: "uuid", nullable: true),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                search_text = table.Column<string>(type: "text", maxLength: 300, nullable: true, computedColumnSql: "coalesce(name, '') || ' ' || coalesce(website, '') || ' ' || coalesce(industry, '') || ' ' || coalesce(email, '')", stored: true),
                address_city = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address_country = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address_postal_code = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address_state = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address_street = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_companies", x => x.id);
                table.UniqueConstraint("ak_companies_tenant_id_id", x => new { x.tenant_id, x.id });
                table.ForeignKey(
                    name: "fk_companies_memberships_tenant_id_owner_id",
                    columns: x => new { x.tenant_id, x.owner_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_companies_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "leads",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                email = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                phone = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                company_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                job_title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                source = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                industry = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                score = table.Column<int>(type: "integer", nullable: false),
                owner_id = table.Column<Guid>(type: "uuid", nullable: true),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                qualified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                converted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                converted_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                converted_company_id = table.Column<Guid>(type: "uuid", nullable: true),
                converted_deal_id = table.Column<Guid>(type: "uuid", nullable: true),
                search_text = table.Column<string>(type: "text", maxLength: 300, nullable: true, computedColumnSql: "coalesce(first_name, '') || ' ' || coalesce(last_name, '') || ' ' || coalesce(email, '') || ' ' || coalesce(phone, '') || ' ' || coalesce(company_name, '')", stored: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_leads", x => x.id);
                table.UniqueConstraint("ak_leads_tenant_id_id", x => new { x.tenant_id, x.id });
                table.CheckConstraint("ck_leads_score", "score BETWEEN 0 AND 100");
                table.ForeignKey(
                    name: "fk_leads_memberships_tenant_id_owner_id",
                    columns: x => new { x.tenant_id, x.owner_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_leads_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "notifications",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                body = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                record_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                record_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notifications", x => x.id);
                table.ForeignKey(
                    name: "fk_notifications_memberships_tenant_id_user_id",
                    columns: x => new { x.tenant_id, x.user_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "team_members",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                team_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                is_lead = table.Column<bool>(type: "boolean", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_team_members", x => x.id);
                table.ForeignKey(
                    name: "fk_team_members_teams_tenant_id_team_id",
                    columns: x => new { x.tenant_id, x.team_id },
                    principalTable: "teams",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_team_members_tenant_memberships_tenant_id_user_id",
                    columns: x => new { x.tenant_id, x.user_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "workflows",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                trigger = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                conditions = table.Column<string>(type: "jsonb", nullable: false),
                actions = table.Column<string>(type: "jsonb", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_workflows", x => x.id);
                table.UniqueConstraint("ak_workflows_tenant_id_id", x => new { x.tenant_id, x.id });
                table.ForeignKey(
                    name: "fk_workflows_memberships_tenant_id_created_by_id",
                    columns: x => new { x.tenant_id, x.created_by_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_workflows_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "contacts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                last_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                email = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                phone = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                job_title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                company_id = table.Column<Guid>(type: "uuid", nullable: true),
                owner_id = table.Column<Guid>(type: "uuid", nullable: true),
                search_text = table.Column<string>(type: "text", maxLength: 300, nullable: true, computedColumnSql: "coalesce(first_name, '') || ' ' || coalesce(last_name, '') || ' ' || coalesce(email, '') || ' ' || coalesce(phone, '') || ' ' || coalesce(job_title, '')", stored: true),
                address_city = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address_country = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address_postal_code = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address_state = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                address_street = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contacts", x => x.id);
                table.UniqueConstraint("ak_contacts_tenant_id_id", x => new { x.tenant_id, x.id });
                table.ForeignKey(
                    name: "fk_contacts_companies_tenant_id_company_id",
                    columns: x => new { x.tenant_id, x.company_id },
                    principalTable: "companies",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contacts_memberships_tenant_id_owner_id",
                    columns: x => new { x.tenant_id, x.owner_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contacts_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "workflow_executions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                workflow_id = table.Column<Guid>(type: "uuid", nullable: false),
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                record_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                record_id = table.Column<Guid>(type: "uuid", nullable: false),
                record_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                event_depth = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_workflow_executions", x => x.id);
                table.ForeignKey(
                    name: "fk_workflow_executions_workflows_tenant_id_workflow_id",
                    columns: x => new { x.tenant_id, x.workflow_id },
                    principalTable: "workflows",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "contact_tags",
            columns: table => new
            {
                contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                tag_id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_tags", x => new { x.contact_id, x.tag_id });
                table.ForeignKey(
                    name: "fk_contact_tags_contacts_tenant_id_contact_id",
                    columns: x => new { x.tenant_id, x.contact_id },
                    principalTable: "contacts",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_tags_tags_tenant_id_tag_id",
                    columns: x => new { x.tenant_id, x.tag_id },
                    principalTable: "tags",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "deals",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                company_id = table.Column<Guid>(type: "uuid", nullable: true),
                contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                exchange_rate = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                base_value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                probability = table.Column<int>(type: "integer", nullable: false),
                expected_close_date = table.Column<DateOnly>(type: "date", nullable: true),
                owner_id = table.Column<Guid>(type: "uuid", nullable: true),
                pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                lost_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                stage_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                board_position = table.Column<double>(type: "double precision", nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                search_text = table.Column<string>(type: "text", maxLength: 300, nullable: true, computedColumnSql: "coalesce(name, '') || ' ' || coalesce(description, '')", stored: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_deals", x => x.id);
                table.UniqueConstraint("ak_deals_tenant_id_id", x => new { x.tenant_id, x.id });
                table.CheckConstraint("ck_deals_closed", "(status = 'Open') = (closed_at IS NULL)");
                table.CheckConstraint("ck_deals_probability", "probability BETWEEN 0 AND 100");
                table.CheckConstraint("ck_deals_value", "value >= 0 AND exchange_rate > 0");
                table.ForeignKey(
                    name: "fk_deals_companies_tenant_id_company_id",
                    columns: x => new { x.tenant_id, x.company_id },
                    principalTable: "companies",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_deals_contacts_tenant_id_contact_id",
                    columns: x => new { x.tenant_id, x.contact_id },
                    principalTable: "contacts",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_deals_memberships_tenant_id_owner_id",
                    columns: x => new { x.tenant_id, x.owner_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_deals_pipeline_stages_tenant_id_stage_id",
                    columns: x => new { x.tenant_id, x.stage_id },
                    principalTable: "pipeline_stages",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_deals_pipelines_tenant_id_pipeline_id",
                    columns: x => new { x.tenant_id, x.pipeline_id },
                    principalTable: "pipelines",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_deals_tenants_tenant_id",
                    column: x => x.tenant_id,
                    principalTable: "tenants",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "activities",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                details = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: true),
                created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                company_id = table.Column<Guid>(type: "uuid", nullable: true),
                deal_id = table.Column<Guid>(type: "uuid", nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                search_text = table.Column<string>(type: "text", maxLength: 300, nullable: true, computedColumnSql: "coalesce(subject, '') || ' ' || coalesce(details, '')", stored: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_activities", x => x.id);
                table.ForeignKey(
                    name: "fk_activities_companies_tenant_id_company_id",
                    columns: x => new { x.tenant_id, x.company_id },
                    principalTable: "companies",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_activities_contacts_tenant_id_contact_id",
                    columns: x => new { x.tenant_id, x.contact_id },
                    principalTable: "contacts",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_activities_deals_tenant_id_deal_id",
                    columns: x => new { x.tenant_id, x.deal_id },
                    principalTable: "deals",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_activities_leads_tenant_id_lead_id",
                    columns: x => new { x.tenant_id, x.lead_id },
                    principalTable: "leads",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_activities_memberships_tenant_id_created_by_id",
                    columns: x => new { x.tenant_id, x.created_by_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "deal_stage_history",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                deal_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_stage_id = table.Column<Guid>(type: "uuid", nullable: true),
                to_stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                changed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                base_value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_deal_stage_history", x => x.id);
                table.ForeignKey(
                    name: "fk_deal_stage_history_deals_tenant_id_deal_id",
                    columns: x => new { x.tenant_id, x.deal_id },
                    principalTable: "deals",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_deal_stage_history_memberships_tenant_id_changed_by_id",
                    columns: x => new { x.tenant_id, x.changed_by_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_deal_stage_history_pipeline_stages_tenant_id_from_stage_id",
                    columns: x => new { x.tenant_id, x.from_stage_id },
                    principalTable: "pipeline_stages",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_deal_stage_history_pipeline_stages_tenant_id_to_stage_id",
                    columns: x => new { x.tenant_id, x.to_stage_id },
                    principalTable: "pipeline_stages",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "notes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                body = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                company_id = table.Column<Guid>(type: "uuid", nullable: true),
                deal_id = table.Column<Guid>(type: "uuid", nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                search_text = table.Column<string>(type: "text", maxLength: 300, nullable: true, computedColumnSql: "coalesce(body, '')", stored: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notes", x => x.id);
                table.ForeignKey(
                    name: "fk_notes_companies_tenant_id_company_id",
                    columns: x => new { x.tenant_id, x.company_id },
                    principalTable: "companies",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_notes_contacts_tenant_id_contact_id",
                    columns: x => new { x.tenant_id, x.contact_id },
                    principalTable: "contacts",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_notes_deals_tenant_id_deal_id",
                    columns: x => new { x.tenant_id, x.deal_id },
                    principalTable: "deals",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_notes_leads_tenant_id_lead_id",
                    columns: x => new { x.tenant_id, x.lead_id },
                    principalTable: "leads",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_notes_memberships_tenant_id_created_by_id",
                    columns: x => new { x.tenant_id, x.created_by_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tasks",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                priority = table.Column<int>(type: "integer", maxLength: 40, nullable: false),
                due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                reminder_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                reminder_sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                overdue_raised_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                assignee_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                company_id = table.Column<Guid>(type: "uuid", nullable: true),
                deal_id = table.Column<Guid>(type: "uuid", nullable: true),
                search_text = table.Column<string>(type: "text", maxLength: 300, nullable: true, computedColumnSql: "coalesce(title, '') || ' ' || coalesce(description, '')", stored: true),
                tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tasks", x => x.id);
                table.ForeignKey(
                    name: "fk_tasks_companies_tenant_id_company_id",
                    columns: x => new { x.tenant_id, x.company_id },
                    principalTable: "companies",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tasks_contacts_tenant_id_contact_id",
                    columns: x => new { x.tenant_id, x.contact_id },
                    principalTable: "contacts",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tasks_deals_tenant_id_deal_id",
                    columns: x => new { x.tenant_id, x.deal_id },
                    principalTable: "deals",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tasks_leads_tenant_id_lead_id",
                    columns: x => new { x.tenant_id, x.lead_id },
                    principalTable: "leads",
                    principalColumns: new[] { "tenant_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tasks_memberships_tenant_id_assignee_id",
                    columns: x => new { x.tenant_id, x.assignee_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tasks_memberships_tenant_id_created_by_id",
                    columns: x => new { x.tenant_id, x.created_by_id },
                    principalTable: "tenant_memberships",
                    principalColumns: new[] { "tenant_id", "user_id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_activities_search_text",
            table: "activities",
            column: "search_text")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "ix_activities_tenant_id_company_id",
            table: "activities",
            columns: new[] { "tenant_id", "company_id" });

        migrationBuilder.CreateIndex(
            name: "ix_activities_tenant_id_contact_id",
            table: "activities",
            columns: new[] { "tenant_id", "contact_id" });

        migrationBuilder.CreateIndex(
            name: "ix_activities_tenant_id_created_by_id",
            table: "activities",
            columns: new[] { "tenant_id", "created_by_id" });

        migrationBuilder.CreateIndex(
            name: "ix_activities_tenant_id_deal_id",
            table: "activities",
            columns: new[] { "tenant_id", "deal_id" });

        migrationBuilder.CreateIndex(
            name: "ix_activities_tenant_id_lead_id",
            table: "activities",
            columns: new[] { "tenant_id", "lead_id" });

        migrationBuilder.CreateIndex(
            name: "ix_activities_tenant_id_occurred_at",
            table: "activities",
            columns: new[] { "tenant_id", "occurred_at" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_logs_tenant_id_entity_type_entity_id",
            table: "audit_logs",
            columns: new[] { "tenant_id", "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_logs_tenant_id_occurred_at",
            table: "audit_logs",
            columns: new[] { "tenant_id", "occurred_at" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_logs_user_id",
            table: "audit_logs",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_companies_search_text",
            table: "companies",
            column: "search_text")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "ix_companies_tenant_id_name",
            table: "companies",
            columns: new[] { "tenant_id", "name" });

        migrationBuilder.CreateIndex(
            name: "ix_companies_tenant_id_owner_id",
            table: "companies",
            columns: new[] { "tenant_id", "owner_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contact_tags_tenant_id_contact_id",
            table: "contact_tags",
            columns: new[] { "tenant_id", "contact_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contact_tags_tenant_id_tag_id",
            table: "contact_tags",
            columns: new[] { "tenant_id", "tag_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contacts_search_text",
            table: "contacts",
            column: "search_text")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "ix_contacts_tenant_id_company_id",
            table: "contacts",
            columns: new[] { "tenant_id", "company_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contacts_tenant_id_created_at",
            table: "contacts",
            columns: new[] { "tenant_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_contacts_tenant_id_email",
            table: "contacts",
            columns: new[] { "tenant_id", "email" });

        migrationBuilder.CreateIndex(
            name: "ix_contacts_tenant_id_owner_id",
            table: "contacts",
            columns: new[] { "tenant_id", "owner_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contacts_tenant_id_phone",
            table: "contacts",
            columns: new[] { "tenant_id", "phone" });

        migrationBuilder.CreateIndex(
            name: "ix_deal_stage_history_tenant_id_changed_at",
            table: "deal_stage_history",
            columns: new[] { "tenant_id", "changed_at" });

        migrationBuilder.CreateIndex(
            name: "ix_deal_stage_history_tenant_id_changed_by_id",
            table: "deal_stage_history",
            columns: new[] { "tenant_id", "changed_by_id" });

        migrationBuilder.CreateIndex(
            name: "ix_deal_stage_history_tenant_id_deal_id",
            table: "deal_stage_history",
            columns: new[] { "tenant_id", "deal_id" });

        migrationBuilder.CreateIndex(
            name: "ix_deal_stage_history_tenant_id_from_stage_id",
            table: "deal_stage_history",
            columns: new[] { "tenant_id", "from_stage_id" });

        migrationBuilder.CreateIndex(
            name: "ix_deal_stage_history_tenant_id_to_stage_id",
            table: "deal_stage_history",
            columns: new[] { "tenant_id", "to_stage_id" });

        migrationBuilder.CreateIndex(
            name: "ix_deals_search_text",
            table: "deals",
            column: "search_text")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "ix_deals_tenant_id_company_id",
            table: "deals",
            columns: new[] { "tenant_id", "company_id" });

        migrationBuilder.CreateIndex(
            name: "ix_deals_tenant_id_contact_id",
            table: "deals",
            columns: new[] { "tenant_id", "contact_id" });

        migrationBuilder.CreateIndex(
            name: "ix_deals_tenant_id_created_at",
            table: "deals",
            columns: new[] { "tenant_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_deals_tenant_id_owner_id_status",
            table: "deals",
            columns: new[] { "tenant_id", "owner_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_deals_tenant_id_pipeline_id_stage_id_board_position",
            table: "deals",
            columns: new[] { "tenant_id", "pipeline_id", "stage_id", "board_position" });

        migrationBuilder.CreateIndex(
            name: "ix_deals_tenant_id_stage_id",
            table: "deals",
            columns: new[] { "tenant_id", "stage_id" });

        migrationBuilder.CreateIndex(
            name: "ix_deals_tenant_id_status_closed_at",
            table: "deals",
            columns: new[] { "tenant_id", "status", "closed_at" });

        migrationBuilder.CreateIndex(
            name: "ix_email_messages_next_attempt_at",
            table: "email_messages",
            column: "next_attempt_at",
            filter: "sent_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_invitations_invited_by_id",
            table: "invitations",
            column: "invited_by_id");

        migrationBuilder.CreateIndex(
            name: "ix_invitations_tenant_id_email",
            table: "invitations",
            columns: new[] { "tenant_id", "email" });

        migrationBuilder.CreateIndex(
            name: "ix_invitations_token_hash",
            table: "invitations",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_leads_search_text",
            table: "leads",
            column: "search_text")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "ix_leads_tenant_id_created_at",
            table: "leads",
            columns: new[] { "tenant_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_leads_tenant_id_email",
            table: "leads",
            columns: new[] { "tenant_id", "email" });

        migrationBuilder.CreateIndex(
            name: "ix_leads_tenant_id_owner_id_status",
            table: "leads",
            columns: new[] { "tenant_id", "owner_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_leads_tenant_id_phone",
            table: "leads",
            columns: new[] { "tenant_id", "phone" });

        migrationBuilder.CreateIndex(
            name: "ix_leads_tenant_id_status",
            table: "leads",
            columns: new[] { "tenant_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_notes_search_text",
            table: "notes",
            column: "search_text")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "ix_notes_tenant_id_company_id",
            table: "notes",
            columns: new[] { "tenant_id", "company_id" });

        migrationBuilder.CreateIndex(
            name: "ix_notes_tenant_id_contact_id",
            table: "notes",
            columns: new[] { "tenant_id", "contact_id" });

        migrationBuilder.CreateIndex(
            name: "ix_notes_tenant_id_created_at",
            table: "notes",
            columns: new[] { "tenant_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_notes_tenant_id_created_by_id",
            table: "notes",
            columns: new[] { "tenant_id", "created_by_id" });

        migrationBuilder.CreateIndex(
            name: "ix_notes_tenant_id_deal_id",
            table: "notes",
            columns: new[] { "tenant_id", "deal_id" });

        migrationBuilder.CreateIndex(
            name: "ix_notes_tenant_id_lead_id",
            table: "notes",
            columns: new[] { "tenant_id", "lead_id" });

        migrationBuilder.CreateIndex(
            name: "ix_notifications_tenant_id_user_id_created_at",
            table: "notifications",
            columns: new[] { "tenant_id", "user_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_notifications_unread",
            table: "notifications",
            columns: new[] { "tenant_id", "user_id" },
            filter: "read_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_outbox_events_next_attempt_at",
            table: "outbox_events",
            column: "next_attempt_at",
            filter: "processed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_pipeline_stages_tenant_id_pipeline_id",
            table: "pipeline_stages",
            columns: new[] { "tenant_id", "pipeline_id" });

        migrationBuilder.CreateIndex(
            name: "ix_pipelines_one_default",
            table: "pipelines",
            column: "tenant_id",
            unique: true,
            filter: "is_default");

        migrationBuilder.CreateIndex(
            name: "ix_role_permission_overrides_tenant_id_role_permission",
            table: "role_permission_overrides",
            columns: new[] { "tenant_id", "role", "permission" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_tags_tenant_id_name",
            table: "tags",
            columns: new[] { "tenant_id", "name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_tasks_search_text",
            table: "tasks",
            column: "search_text")
            .Annotation("Npgsql:IndexMethod", "gin")
            .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_tenant_id_assignee_id_completed_at_due_at",
            table: "tasks",
            columns: new[] { "tenant_id", "assignee_id", "completed_at", "due_at" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_tenant_id_company_id",
            table: "tasks",
            columns: new[] { "tenant_id", "company_id" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_tenant_id_contact_id",
            table: "tasks",
            columns: new[] { "tenant_id", "contact_id" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_tenant_id_created_by_id",
            table: "tasks",
            columns: new[] { "tenant_id", "created_by_id" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_tenant_id_deal_id",
            table: "tasks",
            columns: new[] { "tenant_id", "deal_id" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_tenant_id_due_at",
            table: "tasks",
            columns: new[] { "tenant_id", "due_at" },
            filter: "completed_at IS NULL AND deleted_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_tasks_tenant_id_lead_id",
            table: "tasks",
            columns: new[] { "tenant_id", "lead_id" });

        migrationBuilder.CreateIndex(
            name: "ix_team_members_team_id_user_id",
            table: "team_members",
            columns: new[] { "team_id", "user_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_team_members_tenant_id_team_id",
            table: "team_members",
            columns: new[] { "tenant_id", "team_id" });

        migrationBuilder.CreateIndex(
            name: "ix_team_members_tenant_id_user_id",
            table: "team_members",
            columns: new[] { "tenant_id", "user_id" });

        migrationBuilder.CreateIndex(
            name: "ix_teams_tenant_id_name",
            table: "teams",
            columns: new[] { "tenant_id", "name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_tenant_memberships_user_id",
            table: "tenant_memberships",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_tenants_slug",
            table: "tenants",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_user_claims_user_id",
            table: "user_claims",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_user_logins_user_id",
            table: "user_logins",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_user_sessions_active_tenant_id",
            table: "user_sessions",
            column: "active_tenant_id");

        migrationBuilder.CreateIndex(
            name: "ix_user_sessions_user_id",
            table: "user_sessions",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "users",
            column: "normalized_email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "users",
            column: "normalized_user_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_workflow_executions_tenant_id_next_attempt_at",
            table: "workflow_executions",
            columns: new[] { "tenant_id", "next_attempt_at" },
            filter: "status = 'Pending'");

        migrationBuilder.CreateIndex(
            name: "ix_workflow_executions_tenant_id_workflow_id_created_at",
            table: "workflow_executions",
            columns: new[] { "tenant_id", "workflow_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_workflow_executions_workflow_id_event_id",
            table: "workflow_executions",
            columns: new[] { "workflow_id", "event_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_workflows_tenant_id_created_by_id",
            table: "workflows",
            columns: new[] { "tenant_id", "created_by_id" });

        migrationBuilder.CreateIndex(
            name: "ix_workflows_tenant_id_trigger",
            table: "workflows",
            columns: new[] { "tenant_id", "trigger" },
            filter: "is_active AND deleted_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "activities");

        migrationBuilder.DropTable(
            name: "audit_logs");

        migrationBuilder.DropTable(
            name: "contact_tags");

        migrationBuilder.DropTable(
            name: "data_protection_keys");

        migrationBuilder.DropTable(
            name: "deal_stage_history");

        migrationBuilder.DropTable(
            name: "email_messages");

        migrationBuilder.DropTable(
            name: "invitations");

        migrationBuilder.DropTable(
            name: "notes");

        migrationBuilder.DropTable(
            name: "notifications");

        migrationBuilder.DropTable(
            name: "outbox_events");

        migrationBuilder.DropTable(
            name: "role_permission_overrides");

        migrationBuilder.DropTable(
            name: "tasks");

        migrationBuilder.DropTable(
            name: "team_members");

        migrationBuilder.DropTable(
            name: "user_claims");

        migrationBuilder.DropTable(
            name: "user_logins");

        migrationBuilder.DropTable(
            name: "user_sessions");

        migrationBuilder.DropTable(
            name: "user_tokens");

        migrationBuilder.DropTable(
            name: "workflow_executions");

        migrationBuilder.DropTable(
            name: "tags");

        migrationBuilder.DropTable(
            name: "deals");

        migrationBuilder.DropTable(
            name: "leads");

        migrationBuilder.DropTable(
            name: "teams");

        migrationBuilder.DropTable(
            name: "workflows");

        migrationBuilder.DropTable(
            name: "contacts");

        migrationBuilder.DropTable(
            name: "pipeline_stages");

        migrationBuilder.DropTable(
            name: "companies");

        migrationBuilder.DropTable(
            name: "pipelines");

        migrationBuilder.DropTable(
            name: "tenant_memberships");

        migrationBuilder.DropTable(
            name: "users");

        migrationBuilder.DropTable(
            name: "tenants");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
    }
}
