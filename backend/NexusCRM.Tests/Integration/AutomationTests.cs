using System.Net;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexusCRM.API.Controllers;
using NexusCRM.Application.Audit;
using NexusCRM.Application.Automation;
using NexusCRM.Application.Common;
using NexusCRM.Application.Deals;
using NexusCRM.Application.Leads;
using NexusCRM.Application.Notifications;
using NexusCRM.Application.Pipelines;
using NexusCRM.Application.Tasks;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;
using NexusCRM.Infrastructure.Persistence;
using Npgsql;

namespace NexusCRM.Tests.Integration;

public class AutomationTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task A_new_lead_is_routed_to_the_least_busy_representative_with_a_task_and_a_notification()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var busy = await owner.InviteAsync(TenantRole.SalesRepresentative, "Busy");
        var free = await owner.InviteAsync(TenantRole.SalesRepresentative, "Free");
        await owner.CreateLeadAsync("Existing", ownerId: busy.Me.Id);
        await Api.RunJobsAsync(owner.TenantId);

        var lead = await owner.CreateLeadAsync("Fresh");
        Assert.Null(lead.Owner);
        await Api.RunJobsAsync(owner.TenantId);

        Assert.Equal(free.Me.Id, (await owner.GetAsync<LeadDto>($"leads/{lead.Id}")).Owner!.Id);
        var task = (await free.GetAsync<PagedResult<TaskDto>>($"tasks?leadId={lead.Id}")).Items.Single();
        Assert.Equal(("Follow up with Lena Fresh", TaskPriority.High), (task.Title, task.Priority));
        Assert.Contains((await free.GetAsync<PagedResult<NotificationDto>>("notifications")).Items, n => n.Title == "New lead to contact: Lena Fresh");
    }

    [Fact]
    public async Task Handling_the_same_event_twice_runs_a_workflow_once()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var lead = await owner.CreateLeadAsync("Once", ownerId: owner.Me.Id);
        await Api.RunJobsAsync(owner.TenantId);

        // As after a crash between running the workflow and marking the event as handled.
        await using (var scope = Api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().OutboxEvents
                .Where(e => e.TenantId == owner.TenantId).ExecuteUpdateAsync(s => s.SetProperty(e => e.ProcessedAt, (DateTimeOffset?)null));
        await Api.RunJobsAsync(owner.TenantId);
        Assert.Equal(1, (await owner.GetAsync<PagedResult<TaskDto>>($"tasks?leadId={lead.Id}")).TotalCount);
    }

    [Fact]
    public async Task Conditions_decide_and_the_history_says_why()
    {
        var client = await Api.NewClient().RegisterAsync();
        var workflow = await client.PostAsync<CreatedId>("workflows", new SaveWorkflowRequest(
            "Big deals", null, CrmEventType.DealCreated,
            [new("Value", ConditionOperator.GreaterThan, "10000")],
            [new(WorkflowActionType.CreateTask, WorkflowRecipient.RecordOwner, null, "Review {record}", TaskPriority.Urgent, 4)], true));
        await client.CreateDealAsync("Small", 500);
        await client.CreateDealAsync("Large", 50_000);
        await Api.RunJobsAsync(client.TenantId);

        Assert.Equal(["Review Large"], (await client.GetAsync<PagedResult<TaskDto>>("tasks")).Items.Select(t => t.Title));
        var runs = (await client.GetAsync<PagedResult<WorkflowExecutionDto>>($"workflows/{workflow.Id}/executions")).Items;
        Assert.Equal(WorkflowExecutionStatus.Skipped, runs.Single(r => r.RecordName == "Small").Status);
        Assert.Equal("Created a task.", runs.Single(r => r.RecordName == "Large").Summary);
    }

    [Fact]
    public async Task Entering_negotiation_tells_the_managers()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var manager = await owner.InviteAsync(TenantRole.SalesManager);
        var deal = await owner.CreateDealAsync("Talks");
        var negotiation = (await owner.GetAsync<PipelineDto>($"pipelines/{deal.PipelineId}")).Stages.Single(s => s.Name == "Negotiation");
        await owner.PutAsync<DealDto>($"deals/{deal.Id}/stage", new MoveDealRequest(negotiation.Id, null, null, deal.Version));
        await Api.RunJobsAsync(owner.TenantId);
        Assert.Equal("Talks is now in negotiation", (await manager.GetAsync<PagedResult<NotificationDto>>("notifications")).Items.Single().Title);
    }

    [Fact]
    public async Task Workflows_that_trigger_each_other_stop()
    {
        var client = await Api.NewClient().RegisterAsync();
        await client.InviteAsync(TenantRole.SalesRepresentative);
        // Assigning raises LeadAssigned; the second workflow reacts to it. Depth is limited, so this must settle.
        await client.PostAsync<CreatedId>("workflows", new SaveWorkflowRequest("Echo", null, CrmEventType.LeadAssigned, [],
            [new(WorkflowActionType.CreateTask, WorkflowRecipient.RecordOwner, null, "Echo {record}", TaskPriority.Low, 1)], true));
        var lead = await client.CreateLeadAsync("Chain");
        await Api.RunJobsAsync(client.TenantId);
        Assert.Equal(2, (await client.GetAsync<PagedResult<TaskDto>>($"tasks?leadId={lead.Id}")).TotalCount);
    }

    [Fact]
    public async Task Workflow_definitions_accept_known_fields_only()
    {
        var client = await Api.NewClient().RegisterAsync();
        var response = await client.PostAsync("workflows", new SaveWorkflowRequest("Bad", null, CrmEventType.LeadCreated,
            [new("PasswordHash", ConditionOperator.Contains, "a")],
            [new(WorkflowActionType.Notify, WorkflowRecipient.RecordOwner, null, "x", TaskPriority.Low, 1)], true));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Overdue_and_approaching_tasks_alert_once()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var rep = await owner.InviteAsync(TenantRole.SalesRepresentative);
        await owner.CreateTaskAsync("Late", DateTimeOffset.UtcNow.AddMinutes(-5), rep.Me.Id);
        await owner.CreateTaskAsync("Soon", DateTimeOffset.UtcNow.AddMinutes(30), rep.Me.Id);
        await owner.CreateTaskAsync("Later", DateTimeOffset.UtcNow.AddDays(3), rep.Me.Id);
        await Api.RunJobsAsync(owner.TenantId);
        await Api.RunJobsAsync(owner.TenantId);

        var titles = (await rep.GetAsync<PagedResult<NotificationDto>>("notifications")).Items.Select(n => n.Title).ToList();
        Assert.Single(titles, "Overdue: Late");
        Assert.Single(titles, "Due soon: Soon");
        Assert.Equal(5, titles.Count);
        Assert.Equal(1, (await rep.GetAsync<PagedResult<TaskDto>>("tasks?status=Overdue")).TotalCount);
    }

    [Fact]
    public async Task Notifications_arrive_live_and_only_in_the_organization_they_belong_to()
    {
        var owner = await Api.NewClient().RegisterAsync();
        var rep = await owner.InviteAsync(TenantRole.SalesRepresentative);
        var received = System.Threading.Channels.Channel.CreateUnbounded<NotificationDto>();
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Api.Server.BaseAddress, "/hubs/notifications"), options =>
            {
                options.HttpMessageHandlerFactory = _ => Api.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.Headers["Cookie"] = rep.SessionCookie!;
            })
            .AddJsonProtocol(o => o.PayloadSerializerOptions = ApiClient.Json)
            .Build();
        connection.On<NotificationDto>("NotificationReceived", n => received.Writer.TryWrite(n));
        await connection.StartAsync();

        await owner.CreateLeadAsync("Live", ownerId: rep.Me.Id);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        Assert.Equal("Lena Live was assigned to you", (await received.Reader.ReadAsync(timeout.Token)).Title);

        // After switching away the same open connection stays silent.
        (await rep.PostAsync("organizations", new { name = "Elsewhere", currency = "USD", timeZone = "UTC" })).EnsureSuccessStatusCode();
        await owner.CreateLeadAsync("Hidden", ownerId: rep.Me.Id);
        await Task.Delay(500);
        Assert.False(received.Reader.TryRead(out _));
    }

    [Fact]
    public async Task The_hub_refuses_anonymous_and_foreign_pages()
    {
        var http = Api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsync("/hubs/notifications/negotiate?negotiateVersion=1", null)).StatusCode);
        var request = new HttpRequestMessage(HttpMethod.Post, "/hubs/notifications/negotiate?negotiateVersion=1");
        request.Headers.Add("Origin", "https://evil.test");
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task The_audit_log_is_complete_and_cannot_be_rewritten_by_the_application()
    {
        var client = await Api.NewClient().RegisterAsync();
        var lead = await client.CreateLeadAsync();
        await client.PutAsync<LeadDto>($"leads/{lead.Id}/owner", new AssignRequest(client.Me.Id, lead.Version));
        var entries = (await client.GetAsync<PagedResult<AuditEntryDto>>($"audit-logs?entityId={lead.Id}")).Items;
        Assert.Equal(["Assigned", "Created"], entries.Select(e => e.Action));
        Assert.Equal("Olivia Owner", entries[0].Changes.Single(c => c.Field == "OwnerId").To);
        Assert.All(entries, e => Assert.NotNull(e.CorrelationId));

        await using var connection = new NpgsqlConnection(Api.RuntimeConnection);
        await connection.OpenAsync();
        foreach (var sql in new[] { "UPDATE audit_logs SET action = 'x'", "DELETE FROM audit_logs" })
        {
            await using var command = new NpgsqlCommand(sql, connection);
            var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        }
    }

    [Fact]
    public async Task Health_endpoints_answer_without_signing_in()
    {
        var http = Api.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/health/live")).StatusCode);
        Assert.Contains("\"database\":\"Healthy\"", await http.GetStringAsync("/health/ready"));
    }
}
