using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using NexusCRM.API.Controllers;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Leads;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Tests.Integration;

/// <summary>A browser: keeps cookies and sends the antiforgery token the way Angular does.</summary>
public class ApiClient(HttpClient http, ApiFixture api)
{
    public const string Password = "correct horse battery";
    private string? _csrf;

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public CurrentUserDto Me { get; private set; } = null!;
    public Guid TenantId => Me.Organization!.Id;
    public string? SessionCookie { get; private set; }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, bool withCsrf = true)
    {
        if (withCsrf && _csrf is null && method != HttpMethod.Get) await RefreshAsync();
        var request = new HttpRequestMessage(method, "/api/v1/" + path);
        if (body is HttpContent content) request.Content = content;
        else if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        if (withCsrf && _csrf is not null) request.Headers.Add("X-XSRF-TOKEN", _csrf);

        var response = await http.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
            foreach (var cookie in cookies)
            {
                var value = cookie.Split(';')[0];
                if (value.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal)) _csrf = HttpUtility.UrlDecode(value["XSRF-TOKEN=".Length..]);
                if (value.StartsWith("nexus-session=", StringComparison.Ordinal)) SessionCookie = value;
            }
        return response;
    }

    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(HttpMethod.Get, path);
    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);
    public Task<HttpResponseMessage> PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);
    public Task<HttpResponseMessage> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path);

    public async Task<T> GetAsync<T>(string path) => await ReadAsync<T>(await GetAsync(path));
    public async Task<T> PostAsync<T>(string path, object? body = null) => await ReadAsync<T>(await PostAsync(path, body));
    public async Task<T> PutAsync<T>(string path, object body) => await ReadAsync<T>(await PutAsync(path, body));

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.RequestMessage!.Method} {response.RequestMessage.RequestUri} answered {(int)response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<T>(text, Json)!;
    }

    public async Task RefreshAsync()
    {
        var state = await GetAsync<SessionStateDto>("auth/session");
        if (state.User is not null) Me = state.User;
    }

    /// <summary>Registers a new person who owns a new organization.</summary>
    public async Task<ApiClient> RegisterAsync(string organization = "Test organization")
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        (await PostAsync("auth/register", new RegisterRequest("Olivia", "Owner", email, Password, organization, "UTC"))).EnsureSuccessStatusCode();
        await RefreshAsync();
        return this;
    }

    public async Task<HttpStatusCode> LoginAsync(string email, string password = Password)
    {
        var response = await PostAsync("auth/login", new LoginRequest(email, password, false));
        if (response.IsSuccessStatusCode) await RefreshAsync();
        return response.StatusCode;
    }

    public async Task ConfirmEmailAsync()
    {
        var query = HttpUtility.ParseQueryString((await api.EmailLinkAsync(Me.Email, "/verify-email")).Query);
        (await PostAsync("auth/verify-email", new VerifyEmailRequest(Guid.Parse(query["user"]!), query["token"]!))).EnsureSuccessStatusCode();
        await RefreshAsync();
    }

    /// <summary>Invites somebody with the given role and returns their own signed-in browser.</summary>
    public async Task<ApiClient> InviteAsync(TenantRole role, string firstName = "Test")
    {
        if (!Me.EmailConfirmed) await ConfirmEmailAsync();
        var email = $"{Guid.NewGuid():N}@example.test";
        (await PostAsync("members/invitations", new { email, role })).EnsureSuccessStatusCode();
        var member = api.NewClient();
        await member.AcceptInvitationAsync(email, firstName);
        return member;
    }

    public async Task<HttpResponseMessage> AcceptInvitationAsync(string email, string? firstName = null)
    {
        var token = HttpUtility.ParseQueryString((await api.EmailLinkAsync(email, "/accept-invitation")).Query)["token"]!;
        var response = await PostAsync("auth/invitations/accept",
            new AcceptInvitationRequest(token, firstName, firstName is null ? null : "Member", firstName is null ? null : Password));
        if (response.IsSuccessStatusCode) await RefreshAsync();
        return response;
    }

    public static CreateLeadRequest NewLead(string lastName = "Lead", string? email = null, Guid? ownerId = null, string? phone = null) =>
        new("Lena", lastName, email, phone, "Prospect Ltd", null, LeadSource.Website, null, null, 50, null, ownerId, false);

    public Task<LeadDto> CreateLeadAsync(string lastName = "Lead", string? email = null, Guid? ownerId = null) =>
        PostAsync<LeadDto>("leads", NewLead(lastName, email, ownerId));

    public Task<Application.Deals.DealDto> CreateDealAsync(string name = "Deal", decimal value = 1000, Guid? stageId = null, Guid? ownerId = null) =>
        PostAsync<Application.Deals.DealDto>("deals", new Application.Deals.SaveDealRequest(name, null, null, value, "USD", null, null, null, ownerId, stageId, null, 0));

    public Task<Application.Customers.ContactDto> CreateContactAsync(string lastName = "Contact") =>
        PostAsync<Application.Customers.ContactDto>("contacts", new Application.Customers.SaveContactRequest(
            "Carl", lastName, null, null, null, null, null, null, ["vip"], false, 0));

    public Task<Application.Customers.CompanyDto> CreateCompanyAsync(string name = "Company") =>
        PostAsync<Application.Customers.CompanyDto>("companies", new Application.Customers.SaveCompanyRequest(
            name, null, null, null, null, null, null, null, null, null, 0));

    public Task<Application.Tasks.TaskDto> CreateTaskAsync(string title = "Task", DateTimeOffset? dueAt = null, Guid? assigneeId = null, Guid? leadId = null) =>
        PostAsync<Application.Tasks.TaskDto>("tasks", new Application.Tasks.SaveTaskRequest(
            title, null, TaskPriority.Medium, dueAt, null, assigneeId, leadId, null, null, null, 0));
}
