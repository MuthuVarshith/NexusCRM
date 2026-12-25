using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Identity;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Domain.Automation;

/// <summary>Business events other parts of the system can react to. Also the list of workflow triggers.</summary>
public enum CrmEventType
{
    LeadCreated,
    LeadAssigned,
    LeadStatusChanged,
    DealCreated,
    DealStageChanged,
    DealWon,
    DealLost,
    TaskOverdue,
    TaskCompleted
}

public enum ConditionOperator { Equals, NotEquals, Contains, GreaterThan, LessThan, IsEmpty, IsNotEmpty }

/// <summary>Compares one whitelisted field with a fixed value. Definitions are data; nothing here is executed as code.</summary>
public class WorkflowCondition
{
    public required string Field { get; set; }
    public ConditionOperator Operator { get; set; }
    public string? Value { get; set; }
}

public enum WorkflowActionType { AssignOwner, CreateTask, Notify }

/// <summary>Who an action is aimed at.</summary>
public enum WorkflowRecipient { RecordOwner, SalesManagers, SpecificUser, LeastBusyRepresentative }

public class WorkflowAction
{
    public WorkflowActionType Type { get; set; }
    public WorkflowRecipient Recipient { get; set; }
    public Guid? UserId { get; set; }

    /// <summary>Task title or notification text. Supports the {record} placeholder only.</summary>
    public string? Message { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public int DueInHours { get; set; } = 24;
}

public class Workflow : TenantEntity, IAudited, ISoftDeletable
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    public CrmEventType Trigger { get; set; }
    public List<WorkflowCondition> Conditions { get; set; } = [];
    public List<WorkflowAction> Actions { get; set; } = [];
    public bool IsActive { get; set; } = true;
    public Guid CreatedById { get; set; }
    public TenantMembership CreatedBy { get; set; } = null!;
    public DateTimeOffset? DeletedAt { get; set; }
}

public enum WorkflowExecutionStatus { Pending, Succeeded, Skipped, Failed }

/// <summary>One workflow reacting to one event. The (workflow, event) pair is unique, which prevents double runs.</summary>
public class WorkflowExecution : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid WorkflowId { get; set; }
    public Workflow Workflow { get; set; } = null!;
    public Guid EventId { get; set; }
    public RecordType RecordType { get; set; }
    public Guid RecordId { get; set; }
    public string RecordName { get; set; } = "";
    public WorkflowExecutionStatus Status { get; set; }
    public int Attempts { get; set; }
    public int EventDepth { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public string? Summary { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
