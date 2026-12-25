using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexusCRM.API.Controllers;
using NexusCRM.Application.Activities;
using NexusCRM.Application.Common;
using NexusCRM.Application.Customers;
using NexusCRM.Application.Deals;
using NexusCRM.Application.Leads;
using NexusCRM.Application.Pipelines;
using NexusCRM.Application.Reports;
using NexusCRM.Application.Search;
using NexusCRM.Application.Tasks;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Infrastructure.Persistence;
using NexusCRM.Infrastructure.Persistence.Interceptors;
using Npgsql;

namespace NexusCRM.Tests.Integration;

/// <summary>Proves that two organizations never see or change each other's data, layer by layer.</summary>
public class TenantIsolationTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Records_of_another_organization_do_not_exist_for_every_read_and_write()
    {
        var a = await Api.NewClient().RegisterAsync();
        var b = await Api.NewClient().RegisterAsync();
        var lead = await a.CreateLeadAsync();
        var contact = await a.CreateContactAsync();
        var company = await a.CreateCompanyAsync();
        var deal = await a.CreateDealAsync();
        var task = await a.CreateTaskAsync();
        var note = await a.PostAsync<CreatedId>("notes", new SaveNoteRequest("Secret", lead.Id, null, null, null));
        var team = await a.PostAsync<CreatedId>("teams", new { name = "Team", memberIds = Array.Empty<Guid>() });
        var workflow = (await a.GetAsync<List<Application.Automation.WorkflowDto>>("workflows"))[0];

        var saveContact = new SaveContactRequest("X", "Y", null, null, null, null, null, null, null, true, contact.Version);
        var saveCompany = new SaveCompanyRequest("X", null, null, null, null, null, null, null, null, null, company.Version);
        var saveDeal = new SaveDealRequest("X", null, null, 1, "USD", null, null, null, null, null, null, deal.Version);
        var saveTask = new SaveTaskRequest("X", null, TaskPriority.Low, null, null, null, null, null, null, null, task.Version);
        (HttpMethod Method, string Path, object? Body)[] attempts =
        [
            (HttpMethod.Get, $"leads/{lead.Id}", null),
            (HttpMethod.Get, $"leads/{lead.Id}/history", null),
            (HttpMethod.Put, $"leads/{lead.Id}", new UpdateLeadRequest("X", "Y", null, null, null, null, LeadSource.Other, null, null, 1, null, lead.Version)),
            (HttpMethod.Put, $"leads/{lead.Id}/status", new ChangeLeadStatusRequest(LeadStatus.Contacted, lead.Version)),
            (HttpMethod.Put, $"leads/{lead.Id}/owner", new AssignRequest(b.Me.Id, lead.Version)),
            (HttpMethod.Post, $"leads/{lead.Id}/convert", new ConvertLeadRequest(null, null, false, false, null, 0, null, lead.Version)),
            (HttpMethod.Delete, $"leads/{lead.Id}", null),
            (HttpMethod.Get, $"contacts/{contact.Id}", null),
            (HttpMethod.Put, $"contacts/{contact.Id}", saveContact),
            (HttpMethod.Delete, $"contacts/{contact.Id}", null),
            (HttpMethod.Get, $"companies/{company.Id}", null),
            (HttpMethod.Put, $"companies/{company.Id}", saveCompany),
            (HttpMethod.Delete, $"companies/{company.Id}", null),
            (HttpMethod.Get, $"deals/{deal.Id}", null),
            (HttpMethod.Get, $"deals/{deal.Id}/stages", null),
            (HttpMethod.Put, $"deals/{deal.Id}", saveDeal),
            (HttpMethod.Put, $"deals/{deal.Id}/stage", new MoveDealRequest(deal.Stage.Id, null, null, deal.Version)),
            (HttpMethod.Put, $"deals/{deal.Id}/outcome", new CloseDealRequest(true, null, deal.Version)),
            (HttpMethod.Delete, $"deals/{deal.Id}", null),
            (HttpMethod.Get, $"pipelines/{deal.PipelineId}", null),
            (HttpMethod.Get, $"pipelines/{deal.PipelineId}/board", null),
            (HttpMethod.Delete, $"pipelines/{deal.PipelineId}", null),
            (HttpMethod.Get, $"tasks/{task.Id}", null),
            (HttpMethod.Put, $"tasks/{task.Id}", saveTask),
            (HttpMethod.Put, $"tasks/{task.Id}/completed", new CompleteTaskRequest(true)),
            (HttpMethod.Delete, $"tasks/{task.Id}", null),
            (HttpMethod.Get, $"activities?leadId={lead.Id}", null),
            (HttpMethod.Delete, $"notes/{note.Id}", null),
            (HttpMethod.Delete, $"teams/{team.Id}", null),
            (HttpMethod.Put, $"workflows/{workflow.Id}/active", new { isActive = false }),
            (HttpMethod.Delete, $"workflows/{workflow.Id}", null),
            (HttpMethod.Put, $"members/{a.Me.Id}", new { role = "SupportAgent", isActive = false }),
        ];

        foreach (var (method, path, body) in attempts)
        {
            var response = await b.SendAsync(method, path, body);
            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{method} {path} answered {(int)response.StatusCode}, not 404");
        }

        // Nothing changed for the owner of the data.
        Assert.Equal(lead.Version, (await a.GetAsync<LeadDto>($"leads/{lead.Id}")).Version);
        Assert.Equal(deal.Version, (await a.GetAsync<DealDto>($"deals/{deal.Id}")).Version);
    }

    [Fact]
    public async Task Lists_totals_search_and_exports_only_contain_own_records()
    {
        var a = await Api.NewClient().RegisterAsync();
        var b = await Api.NewClient().RegisterAsync();
        await a.CreateLeadAsync("Isolationprobe");
        await a.CreateContactAsync("Isolationprobe");
        await a.CreateCompanyAsync("Isolationprobe");
        await a.CreateDealAsync("Isolationprobe", 9999);
        await a.CreateTaskAsync("Isolationprobe");

        foreach (var list in new[] { "leads", "contacts", "companies", "deals", "tasks", "activities", "notifications" })
            Assert.Equal(0, (await b.GetAsync<PagedResult<object>>(list)).TotalCount);
        Assert.Empty(await b.GetAsync<List<SearchHit>>("search?q=Isolationprobe"));
        Assert.DoesNotContain("Isolationprobe", await (await b.GetAsync("leads/export")).Content.ReadAsStringAsync());

        var dashboard = await b.GetAsync<DashboardDto>("dashboard?refresh=true");
        Assert.Equal(0, dashboard.Totals.TotalLeads + dashboard.Totals.TotalContacts + dashboard.Totals.TotalCompanies + dashboard.Totals.ActiveDeals);
        Assert.Equal(1, (await a.GetAsync<DashboardDto>("dashboard?refresh=true")).Totals.ActiveDeals);
    }

    [Fact]
    public async Task Records_cannot_be_linked_to_another_organization()
    {
        var a = await Api.NewClient().RegisterAsync();
        var b = await Api.NewClient().RegisterAsync();
        var company = await a.CreateCompanyAsync();
        var lead = await a.CreateLeadAsync();
        var foreignStage = (await a.GetAsync<List<PipelineDto>>("pipelines"))[0].Stages[1].Id;

        HttpStatusCode[] results =
        [
            (await b.PostAsync("contacts", new SaveContactRequest("X", "Y", null, null, null, company.Id, null, null, null, false, 0))).StatusCode,
            (await b.PostAsync("deals", new SaveDealRequest("X", company.Id, null, 1, "USD", null, null, null, null, null, null, 0))).StatusCode,
            (await b.PostAsync("deals", new SaveDealRequest("X", null, null, 1, "USD", null, null, null, null, foreignStage, null, 0))).StatusCode,
            (await b.PostAsync("notes", new SaveNoteRequest("X", lead.Id, null, null, null))).StatusCode,
        ];
        Assert.All(results, status => Assert.Equal(HttpStatusCode.NotFound, status));
        // A person who is not a member cannot be made an owner.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await b.PostAsync("leads", ApiClient.NewLead(ownerId: a.Me.Id))).StatusCode);
    }

    [Fact]
    public async Task Switching_requires_membership_and_changes_everything_the_user_sees()
    {
        var a = await Api.NewClient().RegisterAsync("Alpha");
        var b = await Api.NewClient().RegisterAsync("Beta");
        await a.CreateLeadAsync("Alphalead");
        Assert.Equal(HttpStatusCode.NotFound, (await a.PostAsync("auth/switch-organization", new { organizationId = b.TenantId })).StatusCode);

        var alpha = a.TenantId;
        (await a.PostAsync("organizations", new { name = "Gamma", currency = "EUR", timeZone = "Europe/Paris" })).EnsureSuccessStatusCode();
        await a.RefreshAsync();
        Assert.Equal("Gamma", a.Me.Organization!.Name);
        Assert.Equal(0, (await a.GetAsync<PagedResult<LeadDto>>("leads")).TotalCount);

        (await a.PostAsync("auth/switch-organization", new { organizationId = alpha })).EnsureSuccessStatusCode();
        Assert.Equal(1, (await a.GetAsync<PagedResult<LeadDto>>("leads")).TotalCount);
    }

    [Fact]
    public async Task A_tenant_id_sent_by_the_client_is_ignored()
    {
        var a = await Api.NewClient().RegisterAsync();
        var b = await Api.NewClient().RegisterAsync();
        var lead = await b.PostAsync<LeadDto>("leads", new { firstName = "T", lastName = "T", source = "Other", tenantId = a.TenantId });
        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync($"leads/{lead.Id}")).StatusCode);
        Assert.Equal(0, (await a.GetAsync<PagedResult<LeadDto>>($"leads?tenantId={b.TenantId}")).TotalCount);
    }

    [Fact]
    public async Task The_write_guard_stops_code_that_changes_a_foreign_record()
    {
        var a = await Api.NewClient().RegisterAsync();
        var b = await Api.NewClient().RegisterAsync();
        var runner = Api.Services.GetRequiredService<ITenantScopeRunner>();

        await Assert.ThrowsAsync<TenantIsolationException>(() => runner.RunAsync(b.TenantId, null, services =>
        {
            var db = services.GetRequiredService<AppDbContext>();
            db.Leads.Add(new Lead { FirstName = "X", LastName = "Y", TenantId = a.TenantId });
            return db.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task Row_level_security_holds_even_when_the_application_filters_are_bypassed()
    {
        var a = await Api.NewClient().RegisterAsync();
        var b = await Api.NewClient().RegisterAsync();
        var lead = await a.CreateLeadAsync();
        var runner = Api.Services.GetRequiredService<ITenantScopeRunner>();

        var (visible, updated) = await runner.RunAsync(b.TenantId, null, async services =>
        {
            var db = services.GetRequiredService<AppDbContext>();
            var found = await db.Leads.IgnoreQueryFilters().CountAsync(l => l.Id == lead.Id);
            var changed = await db.Leads.IgnoreQueryFilters().Where(l => l.Id == lead.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.FirstName, "Hacked"));
            return (found, changed);
        });
        Assert.Equal((0, 0), (visible, updated));
    }

    [Fact]
    public async Task The_database_hides_everything_without_an_organization_and_refuses_foreign_inserts()
    {
        var a = await Api.NewClient().RegisterAsync();
        await a.CreateLeadAsync();
        await using var connection = new NpgsqlConnection(Api.RuntimeConnection);
        await connection.OpenAsync();

        Assert.Equal(0L, await Scalar("SELECT count(*) FROM leads"));
        await Scalar($"SELECT set_config('app.tenant_id', '{Guid.NewGuid()}', false)");
        var error = await Assert.ThrowsAsync<PostgresException>(() => Scalar(
            $"INSERT INTO tags (id, tenant_id, name, created_at, updated_at) VALUES (gen_random_uuid(), '{a.TenantId}', 'x', now(), now())"));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);

        async Task<object?> Scalar(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            return await command.ExecuteScalarAsync();
        }
    }

    [Fact]
    public async Task Composite_foreign_keys_refuse_links_across_organizations()
    {
        var a = await Api.NewClient().RegisterAsync();
        var b = await Api.NewClient().RegisterAsync();
        var company = await a.CreateCompanyAsync();
        var contact = await b.CreateContactAsync();

        // The owner of a superuser connection is not subject to row-level security, so only the keys can say no.
        await using var connection = new NpgsqlConnection(Api.OwnerConnection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"UPDATE contacts SET company_id = '{company.Id}' WHERE id = '{contact.Id}'", connection);
        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
    }

    [Fact]
    public async Task Every_table_with_a_tenant_id_has_a_forced_policy_unless_listed_as_exempt()
    {
        await using var connection = new NpgsqlConnection(Api.OwnerConnection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT c.relname FROM pg_class c JOIN pg_attribute a ON a.attrelid = c.oid AND a.attname = 'tenant_id'
            WHERE c.relkind = 'r' AND c.relnamespace = 'public'::regnamespace
              AND NOT (c.relrowsecurity AND c.relforcerowsecurity
                       AND EXISTS (SELECT 1 FROM pg_policy p WHERE p.polrelid = c.oid))
            """, connection);
        var unprotected = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) unprotected.Add(reader.GetString(0));
        Assert.Equal(RowLevelSecurity.Exempt.Order(), unprotected.Order());
    }

    [Fact]
    public async Task Every_tenant_owned_entity_has_the_tenant_query_filter()
    {
        await using var scope = Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var unfiltered = db.Model.GetEntityTypes()
            .Where(t => typeof(ITenantOwned).IsAssignableFrom(t.ClrType) && t.FindDeclaredQueryFilter(QueryFilters.Tenant) is null)
            .Select(t => t.ClrType.Name);
        Assert.Empty(unfiltered);
    }

    [Fact]
    public async Task Pooled_connections_do_not_carry_an_organization_over()
    {
        var clients = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Api.NewClient().RegisterAsync()));
        for (var i = 0; i < clients.Length; i++)
            for (var n = 0; n <= i; n++) await clients[i].CreateLeadAsync($"L{n}");

        // Many overlapping requests reuse the same few connections in every order.
        var checks = Enumerable.Range(0, 80).Select(async n =>
        {
            var i = n % clients.Length;
            Assert.Equal(i + 1, (await clients[i].GetAsync<PagedResult<LeadDto>>("leads")).TotalCount);
        });
        await Task.WhenAll(checks);
    }

    [Fact]
    public void A_scope_cannot_change_organization()
    {
        var work = new WorkContext();
        work.SetTenant(Guid.NewGuid());
        Assert.Throws<InvalidOperationException>(() => work.SetTenant(Guid.NewGuid()));
    }
}
