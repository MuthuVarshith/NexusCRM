using System.Globalization;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Tests.Unit;

public class DomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static Lead NewLead() => new() { FirstName = "A", LastName = "B" };

    private static PipelineStage[] Stages() => [.. Pipeline.CreateDefault().Stages];

    [Fact]
    public void A_lead_can_only_be_converted_when_qualified()
    {
        var lead = NewLead();
        Assert.Throws<DomainException>(() => lead.MarkConverted(Guid.NewGuid(), null, null, Now));
        Assert.Throws<DomainException>(() => lead.ChangeStatus(LeadStatus.Converted, Now));
        lead.ChangeStatus(LeadStatus.Qualified, Now);
        lead.MarkConverted(Guid.NewGuid(), null, null, Now);
        Assert.Equal(LeadStatus.Converted, lead.Status);
        Assert.Throws<DomainException>(() => lead.ChangeStatus(LeadStatus.New, Now));
    }

    [Fact]
    public void Qualifying_again_keeps_the_first_date()
    {
        var lead = NewLead();
        lead.ChangeStatus(LeadStatus.Qualified, Now);
        lead.ChangeStatus(LeadStatus.Contacted, Now.AddDays(1));
        lead.ChangeStatus(LeadStatus.Qualified, Now.AddDays(2));
        Assert.Equal(Now, lead.QualifiedAt);
    }

    [Fact]
    public void Moving_a_deal_keeps_status_probability_and_history_together()
    {
        var stages = Stages();
        var deal = new Deal { Name = "D" };
        deal.SetValue(100, "usd", 1);
        Assert.True(deal.MoveTo(stages[0], null, Now));
        Assert.False(deal.MoveTo(stages[0], null, Now));
        deal.MoveTo(stages[5], null, Now, "Price");
        Assert.Equal((DealStatus.Lost, 0, "Price", Now), (deal.Status, deal.Probability, deal.LostReason, deal.ClosedAt));
        deal.MoveTo(stages[4], null, Now.AddDays(1), "ignored");
        Assert.Equal((DealStatus.Won, 100, null), (deal.Status, deal.Probability, deal.LostReason));
        Assert.Equal(3, deal.StageHistory.Count);
    }

    [Theory]
    [InlineData("10", "0.333333", "3.33")]
    [InlineData("1", "0.125", "0.13")]
    [InlineData("0", "2", "0")]
    public void The_base_value_is_rounded_to_cents(string value, string rate, string expected)
    {
        var deal = new Deal { Name = "D" };
        deal.SetValue(decimal.Parse(value, CultureInfo.InvariantCulture), "eur", decimal.Parse(rate, CultureInfo.InvariantCulture));
        Assert.Equal(("EUR", decimal.Parse(expected, CultureInfo.InvariantCulture)), (deal.Currency, deal.BaseValue));
    }

    [Fact]
    public void Deal_values_must_make_sense()
    {
        var deal = new Deal { Name = "D" };
        Assert.Throws<DomainException>(() => deal.SetValue(-1, "USD", 1));
        Assert.Throws<DomainException>(() => deal.SetValue(1, "USD", 0));
    }

    [Fact]
    public void A_pipeline_needs_open_won_and_lost_stages_with_different_names()
    {
        var pipeline = new Pipeline { Name = "P" };
        PipelineStage Stage(string name, StageKind kind) => new() { Name = name, Kind = kind, Probability = 40 };
        Assert.Throws<DomainException>(() => pipeline.SetStages([Stage("W", StageKind.Won), Stage("L", StageKind.Lost)]));
        Assert.Throws<DomainException>(() => pipeline.SetStages([Stage("O", StageKind.Open), Stage("L", StageKind.Lost)]));
        Assert.Throws<DomainException>(() => pipeline.SetStages([Stage("a", StageKind.Open), Stage("A ", StageKind.Won), Stage("L", StageKind.Lost)]));

        pipeline.SetStages([Stage("L", StageKind.Lost), Stage("W", StageKind.Won), Stage("O", StageKind.Open)]);
        Assert.Equal([("O", 0, 40), ("W", 1, 100), ("L", 2, 0)], pipeline.Stages.OrderBy(s => s.Position).Select(s => (s.Name, s.Position, s.Probability)));
    }

    [Fact]
    public void Postponing_a_task_arms_its_alerts_again()
    {
        var task = new CrmTask { Title = "T" };
        task.Schedule(Now, Now.AddHours(-1));
        task.OverdueRaisedAt = task.ReminderSentAt = Now;
        task.Schedule(Now.AddDays(1), Now.AddHours(-1));
        Assert.Null(task.OverdueRaisedAt);
        Assert.NotNull(task.ReminderSentAt);
        Assert.Throws<DomainException>(() => task.Schedule(Now, Now.AddHours(1)));
    }

    [Fact]
    public void Role_defaults_follow_the_hierarchy()
    {
        Assert.Equal(Enum.GetValues<Permission>().Length, RolePermissions.DefaultsFor(TenantRole.Owner).Count);
        Assert.DoesNotContain(Permission.ViewAllLeads, RolePermissions.DefaultsFor(TenantRole.SalesRepresentative));
        Assert.DoesNotContain(Permission.ManageUsers, RolePermissions.DefaultsFor(TenantRole.SalesManager));
        Assert.Superset(RolePermissions.DefaultsFor(TenantRole.SalesRepresentative).ToHashSet(), RolePermissions.DefaultsFor(TenantRole.SalesManager).ToHashSet());
    }

    [Fact]
    public void Overrides_change_every_role_except_the_owner()
    {
        (Permission, bool)[] overrides = [(Permission.ViewReports, true), (Permission.CreateLead, false)];
        var rep = RolePermissions.Effective(TenantRole.SalesRepresentative, overrides);
        Assert.Contains(Permission.ViewReports, rep);
        Assert.DoesNotContain(Permission.CreateLead, rep);
        Assert.Contains(Permission.CreateLead, RolePermissions.Effective(TenantRole.Owner, overrides));
    }

    [Theory]
    [InlineData(TenantRole.Owner, TenantRole.Owner, true)]
    [InlineData(TenantRole.Admin, TenantRole.Owner, false)]
    [InlineData(TenantRole.Admin, TenantRole.Admin, true)]
    [InlineData(TenantRole.SalesManager, TenantRole.SalesManager, false)]
    [InlineData(TenantRole.SalesManager, TenantRole.SupportAgent, true)]
    [InlineData(TenantRole.SupportAgent, TenantRole.SalesRepresentative, false)]
    public void Nobody_manages_upwards(TenantRole actor, TenantRole target, bool allowed) =>
        Assert.Equal(allowed, RolePermissions.CanManage(actor, target));
}
