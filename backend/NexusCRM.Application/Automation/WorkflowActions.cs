using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Application.Notifications;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Automation;

/// <summary>
/// One kind of workflow step. To add a step, add a value to <see cref="WorkflowActionType"/> and an implementation.
/// Steps only change the current unit of work; the engine saves them together, so a workflow applies fully or not at all.
/// </summary>
public interface IWorkflowActionHandler
{
    WorkflowActionType Type { get; }

    /// <returns>A short sentence for the execution history, and the subject as later steps should see it.</returns>
    Task<(string Summary, WorkflowSubject Subject)> ExecuteAsync(WorkflowAction action, WorkflowSubject subject, CancellationToken ct);
}

public class RecipientResolver(IAppDbContext db)
{
    public async Task<IReadOnlyList<Guid>> ResolveAsync(WorkflowAction action, WorkflowSubject subject, CancellationToken ct)
    {
        var active = db.Memberships.Where(m => m.IsActive);
        switch (action.Recipient)
        {
            case WorkflowRecipient.RecordOwner:
                return await active.Where(m => m.UserId == subject.OwnerId).Select(m => m.UserId).ToListAsync(ct);
            case WorkflowRecipient.SpecificUser:
                return await active.Where(m => m.UserId == action.UserId).Select(m => m.UserId).ToListAsync(ct);
            case WorkflowRecipient.SalesManagers:
                var managers = await active.Where(m => m.Role == TenantRole.SalesManager).Select(m => m.UserId).ToListAsync(ct);
                // Small organizations often have no sales manager; their owners play that part.
                return managers.Count > 0
                    ? managers
                    : await active.Where(m => m.Role == TenantRole.Owner).Select(m => m.UserId).ToListAsync(ct);
            case WorkflowRecipient.LeastBusyRepresentative:
                return await active.Where(m => m.Role == TenantRole.SalesRepresentative)
                    .OrderBy(m => db.Leads.Count(l => l.OwnerId == m.UserId
                        && l.Status != LeadStatus.Converted && l.Status != LeadStatus.Unqualified))
                    .ThenBy(m => m.UserId).Select(m => m.UserId).Take(1).ToListAsync(ct);
            default:
                return [];
        }
    }
}

public class AssignOwnerAction(IAppDbContext db, RecipientResolver recipients, EventRecorder events, Notifier notifier)
    : IWorkflowActionHandler
{
    public WorkflowActionType Type => WorkflowActionType.AssignOwner;

    public async Task<(string, WorkflowSubject)> ExecuteAsync(WorkflowAction action, WorkflowSubject subject, CancellationToken ct)
    {
        if (subject.OwnerId is not null) return ("Kept the current owner.", subject);
        if ((await recipients.ResolveAsync(action, subject, ct)).Cast<Guid?>().FirstOrDefault() is not { } userId)
            return ("Found nobody to assign.", subject);

        if (subject.Type == RecordType.Lead)
        {
            (await db.Leads.FirstAsync(l => l.Id == subject.Id, ct)).OwnerId = userId;
            events.Raise(CrmEventType.LeadAssigned, RecordType.Lead, subject.Id);
            notifier.Notify(userId, NotificationType.LeadAssigned, $"{subject.Name} was assigned to you", null, RecordType.Lead, subject.Id);
        }
        else if (subject.Type == RecordType.Deal)
        {
            (await db.Deals.FirstAsync(d => d.Id == subject.Id, ct)).OwnerId = userId;
            notifier.Notify(userId, NotificationType.DealAssigned, $"{subject.Name} was assigned to you", null, RecordType.Deal, subject.Id);
        }
        else
        {
            (await db.Tasks.FirstAsync(t => t.Id == subject.Id, ct)).AssigneeId = userId;
            notifier.Notify(userId, NotificationType.TaskAssigned, $"New task: {subject.Name}", null, RecordType.Task, subject.Id);
        }
        return ("Assigned an owner.", subject with { OwnerId = userId });
    }
}

public class CreateTaskAction(IAppDbContext db, RecipientResolver recipients, TimeProvider clock) : IWorkflowActionHandler
{
    public WorkflowActionType Type => WorkflowActionType.CreateTask;

    public async Task<(string, WorkflowSubject)> ExecuteAsync(WorkflowAction action, WorkflowSubject subject, CancellationToken ct)
    {
        var assignee = (await recipients.ResolveAsync(action, subject, ct)).Cast<Guid?>().FirstOrDefault();
        var task = new CrmTask
        {
            Title = WorkflowText.Render(action.Message, subject),
            Priority = action.Priority,
            AssigneeId = assignee,
            LeadId = subject.Type == RecordType.Lead ? subject.Id : null,
            DealId = subject.Type == RecordType.Deal ? subject.Id : null
        };
        task.Schedule(clock.GetUtcNow().AddHours(action.DueInHours), null);
        db.Tasks.Add(task);
        return (assignee is null ? "Created an unassigned task." : "Created a task.", subject);
    }
}

public class NotifyAction(RecipientResolver recipients, Notifier notifier) : IWorkflowActionHandler
{
    public WorkflowActionType Type => WorkflowActionType.Notify;

    public async Task<(string, WorkflowSubject)> ExecuteAsync(WorkflowAction action, WorkflowSubject subject, CancellationToken ct)
    {
        var people = await recipients.ResolveAsync(action, subject, ct);
        foreach (var person in people)
            notifier.Notify(person, NotificationType.Workflow, WorkflowText.Render(action.Message, subject), null, subject.Type, subject.Id);
        return (people.Count switch { 0 => "Found nobody to notify.", 1 => "Notified 1 person.", var n => $"Notified {n} people." }, subject);
    }
}

public static class WorkflowText
{
    public const string RecordPlaceholder = "{record}";

    public static string Render(string? template, WorkflowSubject subject)
    {
        var text = (string.IsNullOrWhiteSpace(template) ? RecordPlaceholder : template).Replace(RecordPlaceholder, subject.Name);
        return text.Length > 200 ? text[..200] : text;
    }
}
