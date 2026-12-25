using NexusCRM.Domain.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Domain.Automation;

/// <summary>
/// A business event saved in the same transaction as the change that caused it, then handled in the background.
/// It carries ids only, so the table can be polled across organizations without exposing business data.
/// </summary>
public class OutboxEvent : Entity
{
    /// <summary>Events caused by workflows may start other workflows, but only this many levels deep.</summary>
    public const int MaxDepth = 3;

    public Guid TenantId { get; set; }
    public CrmEventType Type { get; set; }
    public RecordType RecordType { get; set; }
    public Guid RecordId { get; set; }
    public Guid? ActorId { get; set; }
    public int Depth { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public string? LastError { get; set; }
}

public class EmailMessage : Entity
{
    public required string To { get; set; }
    public required string Subject { get; set; }

    /// <summary>Cleared once sent, because it can contain one-time links.</summary>
    public string? HtmlBody { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public string? LastError { get; set; }
}

public enum NotificationType
{
    LeadAssigned,
    DealAssigned,
    DealUpdated,
    DealWon,
    TaskAssigned,
    TaskReminder,
    TaskOverdue,
    Workflow,
    MemberJoined
}

public class Notification : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public NotificationType Type { get; set; }
    public required string Title { get; set; }
    public string? Body { get; set; }
    public RecordType? RecordType { get; set; }
    public Guid? RecordId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}

/// <summary>Append-only. The runtime database role has no UPDATE or DELETE right on this table.</summary>
public class AuditLog : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid? UserId { get; set; }
    public User? User { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public Guid EntityId { get; set; }

    /// <summary>JSON object of changed fields: { "field": { "from": ..., "to": ... } }.</summary>
    public string? Metadata { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
