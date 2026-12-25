using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Automation;

/// <summary>The record a workflow is about, reduced to what conditions and actions may use.</summary>
public record WorkflowSubject(RecordType Type, Guid Id, string Name, Guid? OwnerId, IReadOnlyDictionary<string, string?> Fields);

/// <summary>
/// The complete list of what conditions can read. Definitions name a field from this list; there are no expressions
/// or scripts, so a workflow can never run user-supplied code.
/// </summary>
public static class WorkflowFields
{
    private static readonly string[] Lead = ["Status", "Source", "Score", "Industry", "Location", "CompanyName"];
    private static readonly string[] Deal = ["Stage", "Status", "Value", "Probability", "Currency"];
    private static readonly string[] Task = ["Priority"];

    public static RecordType RecordTypeFor(CrmEventType trigger) => trigger switch
    {
        CrmEventType.LeadCreated or CrmEventType.LeadAssigned or CrmEventType.LeadStatusChanged => RecordType.Lead,
        CrmEventType.TaskOverdue or CrmEventType.TaskCompleted => RecordType.Task,
        _ => RecordType.Deal
    };

    public static IReadOnlyList<string> For(CrmEventType trigger) => RecordTypeFor(trigger) switch
    {
        RecordType.Lead => Lead,
        RecordType.Task => Task,
        _ => Deal
    };

    public static async Task<WorkflowSubject?> LoadAsync(IAppDbContext db, RecordType type, Guid id, CancellationToken ct)
    {
        switch (type)
        {
            case RecordType.Lead:
                var lead = await db.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, ct);
                return lead is null ? null : new(type, id, lead.FullName, lead.OwnerId, new Dictionary<string, string?>
                {
                    ["Status"] = lead.Status.ToString(),
                    ["Source"] = lead.Source.ToString(),
                    ["Score"] = Number(lead.Score),
                    ["Industry"] = lead.Industry,
                    ["Location"] = lead.Location,
                    ["CompanyName"] = lead.CompanyName
                });
            case RecordType.Deal:
                var deal = await db.Deals.AsNoTracking().Include(d => d.Stage).FirstOrDefaultAsync(d => d.Id == id, ct);
                return deal is null ? null : new(type, id, deal.Name, deal.OwnerId, new Dictionary<string, string?>
                {
                    ["Stage"] = deal.Stage.Name,
                    ["Status"] = deal.Status.ToString(),
                    ["Value"] = Number(deal.BaseValue),
                    ["Probability"] = Number(deal.Probability),
                    ["Currency"] = deal.Currency
                });
            case RecordType.Task:
                var task = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
                return task is null ? null : new(type, id, task.Title, task.AssigneeId,
                    new Dictionary<string, string?> { ["Priority"] = task.Priority.ToString() });
            default:
                return null;
        }

        static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    }
}

public static class ConditionEvaluator
{
    public static bool Matches(WorkflowSubject subject, IEnumerable<WorkflowCondition> conditions) =>
        conditions.All(c => Matches(subject.Fields.GetValueOrDefault(c.Field), c.Operator, c.Value));

    public static bool Matches(string? actual, ConditionOperator op, string? expected) => op switch
    {
        ConditionOperator.IsEmpty => string.IsNullOrWhiteSpace(actual),
        ConditionOperator.IsNotEmpty => !string.IsNullOrWhiteSpace(actual),
        ConditionOperator.Equals => AreEqual(actual, expected),
        ConditionOperator.NotEquals => !AreEqual(actual, expected),
        ConditionOperator.Contains => actual?.Contains(expected ?? "", StringComparison.OrdinalIgnoreCase) == true,
        ConditionOperator.GreaterThan => Number(actual) > Number(expected),
        ConditionOperator.LessThan => Number(actual) < Number(expected),
        _ => false
    };

    private static bool AreEqual(string? a, string? b) =>
        Number(a) is { } x && Number(b) is { } y ? x == y : string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static decimal? Number(string? value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : null;
}
