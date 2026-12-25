using FluentValidation;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Automation;
using NexusCRM.Application.Common;
using NexusCRM.Application.Deals;
using NexusCRM.Application.Leads;
using NexusCRM.Application.Reports;
using NexusCRM.Application.Tasks;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace NexusCRM.Tests.Unit;

public class ApplicationTests
{
    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("+47 22 33 44 55", "+47 22 33 44 55")]
    [InlineData("+1+cmd", "'+1+cmd")]
    public void Csv_cells_are_quoted_and_harmless(string value, string expected) => Assert.Equal(expected, Csv.Cell(value));

    [Theory]
    [InlineData("100", ConditionOperator.GreaterThan, "20", true)]
    [InlineData("100", ConditionOperator.LessThan, "20", false)]
    [InlineData("text", ConditionOperator.GreaterThan, "20", false)]
    [InlineData("100.00", ConditionOperator.Equals, "100", true)]
    [InlineData("Negotiation", ConditionOperator.Equals, "negotiation", true)]
    [InlineData(null, ConditionOperator.NotEquals, "x", true)]
    [InlineData("Software house", ConditionOperator.Contains, "SOFT", true)]
    [InlineData(" ", ConditionOperator.IsEmpty, null, true)]
    [InlineData(null, ConditionOperator.IsNotEmpty, null, false)]
    public void Conditions_compare_as_people_expect(string? actual, ConditionOperator op, string? expected, bool result) =>
        Assert.Equal(result, ConditionEvaluator.Matches(actual, op, expected));

    [Fact]
    public void All_conditions_must_match()
    {
        var subject = new WorkflowSubject(RecordType.Lead, Guid.NewGuid(), "N", null, new Dictionary<string, string?> { ["Score"] = "80", ["Source"] = "Event" });
        WorkflowCondition high = new() { Field = "Score", Operator = ConditionOperator.GreaterThan, Value = "50" };
        WorkflowCondition web = new() { Field = "Source", Operator = ConditionOperator.Equals, Value = "Website" };
        Assert.True(ConditionEvaluator.Matches(subject, []));
        Assert.True(ConditionEvaluator.Matches(subject, [high]));
        Assert.False(ConditionEvaluator.Matches(subject, [high, web]));
    }

    [Theory]
    [InlineData(DateRangePreset.Today, "2026-05-13", "2026-05-13")]
    [InlineData(DateRangePreset.Week, "2026-05-11", "2026-05-17")]
    [InlineData(DateRangePreset.Month, "2026-05-01", "2026-05-31")]
    [InlineData(DateRangePreset.Quarter, "2026-04-01", "2026-06-30")]
    public void Presets_cover_whole_calendar_periods(DateRangePreset preset, string first, string last)
    {
        var range = TenantClock.Resolve(new DateRangeQuery { Range = preset }, new DateOnly(2026, 5, 13), TimeZoneInfo.Utc);
        Assert.Equal((DateOnly.Parse(first), DateOnly.Parse(last)), (range.FirstDay, range.LastDay));
    }

    [Fact]
    public void Days_start_at_local_midnight_also_when_clocks_change()
    {
        var newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var range = TenantClock.Resolve(new DateRangeQuery { Range = DateRangePreset.Today }, new DateOnly(2026, 3, 8), newYork);
        Assert.Equal(TimeSpan.FromHours(23), range.End - range.Start);
        // Beirut skips midnight itself.
        var beirut = TimeZoneInfo.FindSystemTimeZoneById("Asia/Beirut");
        Assert.Equal(TimeSpan.Zero, TenantClock.StartOfDay(new DateOnly(2026, 3, 29), beirut).Offset);
    }

    [Fact]
    public void Custom_ranges_must_run_forwards_and_stay_reasonable()
    {
        DateRange Resolve(string from, string to) => TenantClock.Resolve(
            new DateRangeQuery { Range = DateRangePreset.Custom, From = DateOnly.Parse(from), To = DateOnly.Parse(to) }, new DateOnly(2026, 1, 1), TimeZoneInfo.Utc);
        Assert.Throws<DomainException>(() => Resolve("2026-02-01", "2026-01-01"));
        Assert.Throws<DomainException>(() => Resolve("2010-01-01", "2026-01-01"));
        Assert.Equal(TimeSpan.FromDays(2), Resolve("2026-01-01", "2026-01-02") is var r ? r.End - r.Start : default);
    }

    [Theory]
    [InlineData("user@example.com", true)]
    [InlineData("user@localhost", false)]
    [InlineData("two@@example.com", false)]
    [InlineData("sp ace@example.com", false)]
    [InlineData("@example.com", false)]
    public void Email_addresses(string value, bool valid) => Assert.Equal(valid, ValidationRules.IsEmail(value));

    [Fact]
    public void Lead_validation_names_each_problem()
    {
        var request = new CreateLeadRequest("", new string('x', 101), "bad", "call me", null, null, (LeadSource)99, null, null, 101, null, null, false);
        var fields = new CreateLeadValidator().Validate(request).Errors.Select(e => e.PropertyName).Distinct().Order();
        Assert.Equal(["Email", "FirstName", "LastName", "Phone", "Score", "Source"], fields);
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("example.com", false)]
    [InlineData(null, true)]
    public void Websites_must_be_safe_links(string? url, bool valid)
    {
        var validator = new InlineValidator<Wrapper>();
        validator.RuleFor(x => x.Value).OptionalUrl();
        Assert.Equal(valid, validator.Validate(new Wrapper(url)).IsValid);
    }

    private sealed record Wrapper(string? Value);

    [Fact]
    public void Deal_and_task_validation()
    {
        var deal = new SaveDealRequest("D", null, null, -1, "US", 0, 101, null, null, null, null, 0);
        Assert.Equal(["Currency", "ExchangeRate", "Probability", "Value"], new SaveDealValidator().Validate(deal).Errors.Select(e => e.PropertyName).Distinct().Order());
        var due = DateTimeOffset.UnixEpoch;
        var task = new SaveTaskRequest("T", null, TaskPriority.Low, due, due.AddHours(1), null, null, null, null, null, 0);
        Assert.False(new SaveTaskValidator().Validate(task).IsValid);
        Assert.False(new RegisterValidator().Validate(new RegisterRequest("A", "B", "", "x", "O", null)).IsValid);
    }

    [Fact]
    public void Workflow_validation_ties_fields_to_triggers_and_recipients_to_actions()
    {
        var valid = new SaveWorkflowRequest("W", null, CrmEventType.DealCreated, [new("Value", ConditionOperator.GreaterThan, "5")],
            [new(WorkflowActionType.Notify, WorkflowRecipient.RecordOwner, null, "Hi", TaskPriority.Low, 1)], true);
        var validator = new SaveWorkflowValidator();
        Assert.True(validator.Validate(valid).IsValid);
        Assert.False(validator.Validate(valid with { Trigger = CrmEventType.LeadCreated }).IsValid);
        Assert.False(validator.Validate(valid with { Conditions = [new("Value", ConditionOperator.GreaterThan, "many")] }).IsValid);
        Assert.False(validator.Validate(valid with { Actions = [] }).IsValid);
        Assert.False(validator.Validate(valid with { Actions = [new(WorkflowActionType.AssignOwner, WorkflowRecipient.SalesManagers, null, null, TaskPriority.Low, 1)] }).IsValid);
        Assert.False(validator.Validate(valid with { Actions = [new(WorkflowActionType.Notify, WorkflowRecipient.SpecificUser, null, "Hi", TaskPriority.Low, 1)] }).IsValid);
    }

    [Fact]
    public void Starter_workflows_pass_the_same_validation_as_any_other()
    {
        foreach (var w in StarterWorkflows.Create(Guid.NewGuid()))
        {
            var request = new SaveWorkflowRequest(w.Name, w.Description, w.Trigger,
                w.Conditions.Select(c => new ConditionDto(c.Field, c.Operator, c.Value)).ToList(),
                w.Actions.Select(a => new ActionDto(a.Type, a.Recipient, a.UserId, a.Message, a.Priority, a.DueInHours)).ToList(), true);
            Assert.Empty(new SaveWorkflowValidator().Validate(request).Errors);
        }
    }

    [Fact]
    public void Retries_wait_longer_each_time_up_to_an_hour()
    {
        Assert.Equal([30, 60, 120, 240], Enumerable.Range(1, 4).Select(n => (int)Backoff.After(n).TotalSeconds));
        Assert.Equal(TimeSpan.FromHours(1), Backoff.After(50));
    }

    [Fact]
    public async Task Summaries_are_never_shared_between_organizations_users_or_permissions()
    {
        var keys = new List<string>();
        var store = Substitute.For<IDistributedCache>();
        store.GetAsync(Arg.Do<string>(keys.Add), Arg.Any<CancellationToken>()).Returns((byte[]?)null);
        var (tenant, user) = (Guid.NewGuid(), Guid.NewGuid());
        await Read(tenant, user, TenantRole.Owner);
        await Read(Guid.NewGuid(), user, TenantRole.Owner);
        await Read(tenant, Guid.NewGuid(), TenantRole.Owner);
        await Read(tenant, user, TenantRole.SalesRepresentative);
        Assert.Equal(4, keys.Distinct().Count());

        Task Read(Guid t, Guid u, TenantRole role) =>
            new SummaryCache(store, Work(t, u, role), NullLogger<SummaryCache>.Instance).GetOrCreateAsync("d", false, () => Task.FromResult("v"), default);
    }

    [Fact]
    public async Task A_broken_cache_does_not_break_the_page()
    {
        var store = Substitute.For<IDistributedCache>();
        store.GetAsync(default!, default).ThrowsAsyncForAnyArgs(new TimeoutException());
        store.SetAsync(default!, default!, default!, default).ThrowsAsyncForAnyArgs(new TimeoutException());
        var cache = new SummaryCache(store, Work(Guid.NewGuid(), Guid.NewGuid(), TenantRole.Owner), NullLogger<SummaryCache>.Instance);
        Assert.Equal("fresh", await cache.GetOrCreateAsync("d", false, () => Task.FromResult("fresh"), default));
    }

    private static WorkContext Work(Guid tenant, Guid user, TenantRole role)
    {
        var work = new WorkContext();
        work.SetUser(user, null);
        work.SetMembership(tenant, role, RolePermissions.DefaultsFor(role));
        return work;
    }
}
