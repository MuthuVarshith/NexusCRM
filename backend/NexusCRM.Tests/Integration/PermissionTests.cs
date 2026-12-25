using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using NexusCRM.Application.Common;
using NexusCRM.Application.Deals;
using NexusCRM.Application.Leads;
using NexusCRM.Application.Organizations;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Tests.Integration;

public class PermissionTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task A_sales_representative_sees_and_changes_only_their_own_leads_and_deals()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var rep = await owner.InviteAsync(TenantRole.SalesRepresentative);
        var foreignLead = await owner.CreateLeadAsync("Owners", ownerId: owner.Me.Id);
        var foreignDeal = await owner.CreateDealAsync("Owners");
        var assigned = await owner.CreateLeadAsync("Assigned", ownerId: rep.Me.Id);
        var own = await rep.CreateLeadAsync("Own");

        Assert.Equal(rep.Me.Id, own.Owner!.Id);
        Assert.Equal([assigned.Id, own.Id], (await rep.GetAsync<PagedResult<LeadDto>>("leads")).Items.Select(l => l.Id).Order());
        Assert.Equal(0, (await rep.GetAsync<PagedResult<DealDto>>("deals")).TotalCount);
        Assert.Equal(HttpStatusCode.NotFound, (await rep.GetAsync($"leads/{foreignLead.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await rep.GetAsync($"deals/{foreignDeal.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await rep.GetAsync($"activities?dealId={foreignDeal.Id}")).StatusCode);
        Assert.Equal(3, (await owner.GetAsync<PagedResult<LeadDto>>("leads")).TotalCount);
    }

    [Theory]
    [InlineData(TenantRole.SalesRepresentative)]
    [InlineData(TenantRole.SupportAgent)]
    public async Task Restricted_roles_are_refused_what_their_role_does_not_include(TenantRole role)
    {
        var owner = await Api.NewClient().RegisterAsync();
        var member = await owner.InviteAsync(role);
        var contact = await owner.CreateContactAsync();

        (HttpMethod, string, object?)[] refused =
        [
            (HttpMethod.Delete, $"contacts/{contact.Id}", null),
            (HttpMethod.Get, "leads/export", null),
            (HttpMethod.Get, "contacts/export", null),
            (HttpMethod.Get, "reports/sales", null),
            (HttpMethod.Get, "workflows", null),
            (HttpMethod.Get, "members", null),
            (HttpMethod.Get, "audit-logs", null),
            (HttpMethod.Post, "members/invitations", new { email = "x@example.test", role = "Owner" }),
            (HttpMethod.Post, "teams", new { name = "T", memberIds = Array.Empty<Guid>() }),
            (HttpMethod.Put, "organizations/current", new { name = "Mine", currency = "USD", timeZone = "UTC" }),
            (HttpMethod.Post, "pipelines", new { name = "P", stages = Array.Empty<object>() })
        ];
        foreach (var (method, path, body) in refused)
        {
            var response = await member.SendAsync(method, path, body);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{role}: {method} {path} answered {(int)response.StatusCode}");
        }
        Assert.Equal(role == TenantRole.SupportAgent ? HttpStatusCode.Forbidden : HttpStatusCode.OK, (await member.GetAsync("leads")).StatusCode);
    }

    [Fact]
    public async Task A_representative_cannot_give_leads_to_others()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var rep = await owner.InviteAsync(TenantRole.SalesRepresentative);
        var lead = await rep.CreateLeadAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await rep.PutAsync($"leads/{lead.Id}/owner", new AssignRequest(owner.Me.Id, lead.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await rep.PostAsync("leads", ApiClient.NewLead(ownerId: owner.Me.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await rep.PostAsync("leads/bulk", new BulkUpdateLeadsRequest([lead.Id], null, null, true))).StatusCode);
    }

    [Fact]
    public async Task Roles_differ_between_organizations()
    {
        var first = await Api.NewClient().RegisterAsync("First");
        var second = await Api.NewClient().RegisterAsync("Second");
        // The owner of "First" joins "Second" as a support agent, using their existing account.
        await second.ConfirmEmailAsync();
        (await second.PostAsync("members/invitations", new { email = first.Me.Email, role = TenantRole.SupportAgent })).EnsureSuccessStatusCode();
        (await first.AcceptInvitationAsync(first.Me.Email)).EnsureSuccessStatusCode();

        Assert.Equal("Second", first.Me.Organization!.Name);
        Assert.Equal(HttpStatusCode.Forbidden, (await first.GetAsync("leads")).StatusCode);
        var home = first.Me.Organizations.Single(o => o.Name == "First");
        (await first.PostAsync("auth/switch-organization", new { organizationId = home.Id })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("leads")).StatusCode);
    }

    [Fact]
    public async Task Permission_overrides_apply_at_once_and_only_in_that_organization()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var other = await Api.NewClient().RegisterAsync();
        var rep = await owner.InviteAsync(TenantRole.SalesRepresentative);
        var otherRep = await other.InviteAsync(TenantRole.SalesRepresentative);

        var granted = RolePermissions.DefaultsFor(TenantRole.SalesRepresentative).Append(Permission.ViewReports).Except([Permission.CreateLead]).ToList();
        (await owner.PutAsync("organizations/current/roles/SalesRepresentative", new UpdateRolePermissionsRequest(granted))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await rep.GetAsync("reports/leads")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await rep.PostAsync("leads", ApiClient.NewLead())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherRep.GetAsync("reports/leads")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await otherRep.PostAsync("leads", ApiClient.NewLead())).StatusCode);
    }

    [Fact]
    public async Task Administrators_cannot_raise_themselves_or_touch_owners()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var admin = await owner.InviteAsync(TenantRole.Admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsync($"members/{owner.Me.Id}", new UpdateMemberRequest(TenantRole.SupportAgent, true))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PutAsync($"members/{admin.Me.Id}", new UpdateMemberRequest(TenantRole.Owner, true))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsync("organizations/current/roles/Admin", new UpdateRolePermissionsRequest([]))).StatusCode);
        await admin.ConfirmOrSkipAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync("members/invitations", new InviteMemberRequest("x@example.test", TenantRole.Owner))).StatusCode);
    }

    [Fact]
    public async Task A_deactivated_member_loses_access_immediately_but_keeps_other_organizations()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var member = await owner.InviteAsync(TenantRole.SalesManager);
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("leads")).StatusCode);

        (await owner.PutAsync($"members/{member.Me.Id}", new UpdateMemberRequest(TenantRole.SalesManager, false))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("leads")).StatusCode);
        await member.RefreshAsync();
        Assert.Null(member.Me.Organization);
        // They can still sign in and start their own organization.
        (await member.PostAsync("organizations", new { name = "Own", currency = "USD", timeZone = "UTC" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("leads")).StatusCode);
    }

    [Fact]
    public async Task An_invitation_works_once_and_needs_the_invited_account()
    {
        var owner = await Api.NewClient().RegisterAsync();
        await owner.ConfirmEmailAsync();
        var existing = await Api.NewClient().RegisterAsync();
        (await owner.PostAsync("members/invitations", new InviteMemberRequest(existing.Me.Email, TenantRole.Admin))).EnsureSuccessStatusCode();

        // Somebody who got hold of the link but not of the account cannot use it.
        Assert.Equal(HttpStatusCode.Conflict, (await Api.NewClient().AcceptInvitationAsync(existing.Me.Email, "Thief")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await existing.AcceptInvitationAsync(existing.Me.Email)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await existing.AcceptInvitationAsync(existing.Me.Email)).StatusCode);
    }

    [Fact]
    public void Every_request_body_has_a_validator()
    {
        var missing = Api.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .SelectMany(a => a.Parameters.Where(p => p.BindingInfo?.BindingSource == BindingSource.Body))
            .Select(p => p.ParameterType).Distinct()
            .Where(t => Api.Services.GetService(typeof(FluentValidation.IValidator<>).MakeGenericType(t)) is null)
            .Select(t => t.Name).ToList();
        Assert.Empty(missing);
    }
}

internal static class ClientExtensions
{
    /// <summary>Invited people are confirmed already; registered ones are not.</summary>
    public static Task ConfirmOrSkipAsync(this ApiClient client) => client.Me.EmailConfirmed ? Task.CompletedTask : client.ConfirmEmailAsync();
}
