using NexusCRM.Domain.Common;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Domain.Crm;

public enum ActivityType { Call, Meeting, Email, Interaction }

/// <summary>Something that happened with a customer, logged by a member.</summary>
public class Activity : TenantEntity, ILinkedRecord, ISoftDeletable, IAudited
{
    public ActivityType Type { get; set; }
    public required string Subject { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public int? DurationMinutes { get; set; }
    public Guid CreatedById { get; set; }
    public TenantMembership CreatedBy { get; set; } = null!;
    public Guid? LeadId { get; set; }
    public Lead? Lead { get; set; }
    public Guid? ContactId { get; set; }
    public Contact? Contact { get; set; }
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public Guid? DealId { get; set; }
    public Deal? Deal { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>Free text kept on a record. Notes appear in the same timeline as activities.</summary>
public class Note : TenantEntity, ILinkedRecord, ISoftDeletable, IAudited
{
    public required string Body { get; set; }
    public Guid CreatedById { get; set; }
    public TenantMembership CreatedBy { get; set; } = null!;
    public Guid? LeadId { get; set; }
    public Lead? Lead { get; set; }
    public Guid? ContactId { get; set; }
    public Contact? Contact { get; set; }
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public Guid? DealId { get; set; }
    public Deal? Deal { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

public enum TaskPriority { Low, Medium, High, Urgent }

/// <summary>Named CrmTask in code to stay clear of <see cref="System.Threading.Tasks.Task"/>.</summary>
public class CrmTask : CrmRecord, ILinkedRecord
{
    public required string Title { get; set; }
    public string? Description { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTimeOffset? DueAt { get; private set; }
    public DateTimeOffset? ReminderAt { get; private set; }
    public DateTimeOffset? ReminderSentAt { get; set; }
    public DateTimeOffset? OverdueRaisedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public Guid? AssigneeId { get; set; }
    public TenantMembership? Assignee { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? LeadId { get; set; }
    public Lead? Lead { get; set; }
    public Guid? ContactId { get; set; }
    public Contact? Contact { get; set; }
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public Guid? DealId { get; set; }
    public Deal? Deal { get; set; }

    /// <summary>Changing a date re-arms its alert, so a postponed task reminds again.</summary>
    public void Schedule(DateTimeOffset? dueAt, DateTimeOffset? reminderAt)
    {
        if (reminderAt is not null && dueAt is not null && reminderAt > dueAt)
            throw new DomainException("The reminder must be before the due date.");
        if (DueAt != dueAt) OverdueRaisedAt = null;
        if (ReminderAt != reminderAt) ReminderSentAt = null;
        DueAt = dueAt;
        ReminderAt = reminderAt;
    }

    public void Complete(DateTimeOffset now) => CompletedAt ??= now;

    public void Reopen() => CompletedAt = null;
}
