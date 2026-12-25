# Multi-tenancy

All organizations share one database and schema. Every row of CRM data has a `tenant_id`. Separate databases would
isolate more strongly but make migrations, cost and people with several organizations much harder.

Shared tables fail when somebody forgets a condition, so four independent layers have to fail before data leaks.

| Layer | What it does | Where |
| --- | --- | --- |
| 1. Context | The organization comes from the server-side session, together with an active membership. A tenant id sent by a client is ignored. It can be set once per request. | `SessionService`, `WorkContext` |
| 2. Query filter | EF Core adds the condition to every query. | `AppDbContext` |
| 3. Write guard | Saving a record of another organization throws. | `TenantWriteGuard` |
| 4. Row-level security | PostgreSQL itself hides and refuses rows of other organizations, also for raw SQL. | `RowLevelSecurity` |

Composite foreign keys also make links across organizations impossible.

## Row-level security

When a connection leaves the pool, the API sets `app.tenant_id` on it. It always does, also to an empty value, so
nothing carries over from the previous use. Each table has this policy:

```sql
CREATE POLICY tenant_isolation ON leads
  USING (tenant_id = (SELECT app_current_tenant()))
  WITH CHECK (tenant_id = (SELECT app_current_tenant()));
```

Without an organization, a query returns nothing. The API signs in as `nexuscrm_app`, which owns no tables and has
`NOBYPASSRLS`. Only the migration step uses the owner account.

Three tables have a `tenant_id` but no policy, because they are read before an organization is known:
`tenant_memberships`, `invitations` and `outbox_events`. They contain no CRM data. The list is in code and a test keeps it
complete.

> Do not put PgBouncer in transaction mode between the API and PostgreSQL. It shares connections between
> transactions, and the setting would apply to the wrong one.

## Outside requests

Jobs use `ITenantScopeRunner`, which opens a new scope for exactly one organization. Cache keys contain organization, user
and permissions. SignalR groups contain organization and user. The browser reloads the page when the organization changes.

## Adding a table

1. Let the entity extend `TenantEntity` (or implement `ITenantOwned`). The query filter and write guard follow.
2. In its configuration, use composite foreign keys to other tenant tables, as the existing configurations do.
3. In the migration, call `RowLevelSecurity.Enable(migrationBuilder, "table_name")`.
4. Add it to `Records_of_another_organization_do_not_exist_for_every_read_and_write` if it has endpoints.

`Every_table_with_a_tenant_id_has_a_forced_policy_unless_listed_as_exempt` fails when step 3 is forgotten.
