using System.Net;
using System.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexusCRM.API.Controllers;
using NexusCRM.Application.Auth;
using NexusCRM.Infrastructure.Persistence;

namespace NexusCRM.Tests.Integration;

public class AuthTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Registration_signs_in_the_owner_of_a_ready_to_use_organization()
    {
        var client = await Api.NewClient().RegisterAsync("Acme");
        Assert.Equal("Acme", client.Me.Organization!.Name);
        Assert.Equal(Domain.Identity.TenantRole.Owner, client.Me.Organization.Role);
        Assert.False(client.Me.EmailConfirmed);
        Assert.Single(await client.GetAsync<List<Application.Pipelines.PipelineDto>>("pipelines"));
    }

    [Fact]
    public async Task Registration_reports_problems_per_field()
    {
        var response = await Api.NewClient().PostAsync("auth/register", new RegisterRequest("", "B", "nonsense", "short", "Org", "Mars/Base"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"firstName\"", body);
        Assert.Contains("\"email\"", body);
        Assert.Contains("\"timeZone\"", body);
    }

    [Fact]
    public async Task A_weak_password_and_a_used_email_are_refused_without_leaving_anything_behind()
    {
        var existing = await Api.NewClient().RegisterAsync();
        var weak = await Api.NewClient().PostAsync("auth/register", new RegisterRequest("A", "B", "weak@example.test", "short", "Org", null));
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Contains("\"password\"", await weak.Content.ReadAsStringAsync());

        var used = await Api.NewClient().PostAsync("auth/register", new RegisterRequest("A", "B", existing.Me.Email, ApiClient.Password, "Leftover org", null));
        Assert.Equal(HttpStatusCode.BadRequest, used.StatusCode);
        await using var scope = Api.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tenants.AnyAsync(t => t.Name == "Leftover org"));
    }

    [Fact]
    public async Task Logging_out_ends_the_session_on_the_server()
    {
        var client = await Api.NewClient().RegisterAsync();
        var stolenCookie = client.SessionCookie!;
        (await client.PostAsync("auth/logout")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("leads")).StatusCode);

        // A copy of the cookie is worthless too.
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/leads");
        request.Headers.Add("Cookie", stolenCookie);
        var http = Api.CreateClient(new() { HandleCookies = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_account_look_the_same_and_repeated_failures_lock()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var browser = Api.NewClient();
        var wrong = await browser.PostAsync("auth/login", new LoginRequest(owner.Me.Email, "wrong password", false));
        var unknown = await browser.PostAsync("auth/login", new LoginRequest("nobody@example.test", "wrong password", false));
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (wrong.StatusCode, unknown.StatusCode));
        Assert.Equal(await Title(wrong), await Title(unknown));

        for (var i = 0; i < 4; i++) await browser.LoginAsync(owner.Me.Email, "wrong password");
        Assert.Equal(HttpStatusCode.Unauthorized, await browser.LoginAsync(owner.Me.Email));

        static async Task<string?> Title(HttpResponseMessage r) =>
            System.Text.Json.JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("title").GetString();
    }

    [Fact]
    public async Task A_password_reset_works_once_and_signs_out_everywhere()
    {
        var client = await Api.NewClient().RegisterAsync();
        var browser = Api.NewClient();
        Assert.Equal(HttpStatusCode.Accepted, (await browser.PostAsync("auth/forgot-password", new { email = client.Me.Email })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await browser.PostAsync("auth/forgot-password", new { email = "nobody@example.test" })).StatusCode);

        var query = HttpUtility.ParseQueryString((await Api.EmailLinkAsync(client.Me.Email, "/reset-password")).Query);
        var reset = new ResetPasswordRequest(query["email"]!, query["token"]!, "another good password");
        (await browser.PostAsync("auth/reset-password", reset)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await browser.PostAsync("auth/reset-password", reset)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("leads")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await browser.LoginAsync(client.Me.Email));
        Assert.Equal(HttpStatusCode.NoContent, await browser.LoginAsync(client.Me.Email, "another good password"));
    }

    [Fact]
    public async Task Writes_without_the_antiforgery_token_are_refused()
    {
        var client = await Api.NewClient().RegisterAsync();
        var response = await client.SendAsync(HttpMethod.Post, "leads", ApiClient.NewLead(), withCsrf: false);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("antiforgery", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_session_cookie_is_not_readable_by_scripts()
    {
        var client = Api.NewClient();
        await client.RefreshAsync();
        var response = await client.PostAsync("auth/register", new RegisterRequest("A", "B", $"{Guid.NewGuid():N}@example.test", ApiClient.Password, "Org", null));
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("nexus-session=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Other_sessions_can_be_listed_and_revoked()
    {
        var laptop = await Api.NewClient().RegisterAsync();
        var phone = Api.NewClient();
        await phone.LoginAsync(laptop.Me.Email);

        var sessions = await laptop.GetAsync<List<SessionDto>>("auth/sessions");
        Assert.Equal(2, sessions.Count);
        (await laptop.DeleteAsync($"auth/sessions/{sessions.Single(s => !s.IsCurrent).Id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("leads")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("leads")).StatusCode);

        var stranger = await Api.NewClient().RegisterAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"auth/sessions/{sessions.Single(s => s.IsCurrent).Id}")).StatusCode);
    }

    [Fact]
    public async Task Anonymous_visitors_reach_only_the_public_endpoints()
    {
        var visitor = Api.NewClient();
        Assert.Null((await visitor.GetAsync<SessionStateDto>("auth/session")).User);
        foreach (var path in new[] { "leads", "contacts", "companies", "deals", "pipelines", "activities", "tasks", "dashboard", "reports/leads", "workflows", "members", "members/options", "teams", "audit-logs", "notifications", "search?q=ab", "organizations/current", "auth/sessions" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Errors_do_not_reveal_internals()
    {
        var client = await Api.NewClient().RegisterAsync();
        var malformed = await client.PostAsync("leads", new StringContent("{ not json", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        var text = await malformed.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", text);
        Assert.DoesNotContain("NexusCRM.", text);
    }
}
