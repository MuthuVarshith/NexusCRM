using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Automation;

/// <summary>Rules every new organization starts with. They are ordinary workflows and can be edited or switched off.</summary>
public static class StarterWorkflows
{
    public static IEnumerable<Workflow> Create(Guid createdById) =>
    [
        new()
        {
            Name = "Route new leads",
            Description = "Gives a new unassigned lead to the sales representative with the fewest open leads and sets up a first call.",
            Trigger = CrmEventType.LeadCreated,
            CreatedById = createdById,
            // Without this, one import would create thousands of follow-up tasks.
            Conditions = [new() { Field = "Source", Operator = ConditionOperator.NotEquals, Value = nameof(LeadSource.Import) }],
            Actions =
            [
                new() { Type = WorkflowActionType.AssignOwner, Recipient = WorkflowRecipient.LeastBusyRepresentative },
                new() { Type = WorkflowActionType.CreateTask, Recipient = WorkflowRecipient.RecordOwner, Message = "Follow up with {record}", Priority = TaskPriority.High, DueInHours = 24 },
                new() { Type = WorkflowActionType.Notify, Recipient = WorkflowRecipient.RecordOwner, Message = "New lead to contact: {record}" }
            ]
        },
        new()
        {
            Name = "Watch negotiations",
            Description = "Tells sales managers when a deal enters negotiation and reminds the owner to follow up.",
            Trigger = CrmEventType.DealStageChanged,
            CreatedById = createdById,
            Conditions = [new() { Field = "Stage", Operator = ConditionOperator.Equals, Value = "Negotiation" }],
            Actions =
            [
                new() { Type = WorkflowActionType.Notify, Recipient = WorkflowRecipient.SalesManagers, Message = "{record} is now in negotiation" },
                new() { Type = WorkflowActionType.CreateTask, Recipient = WorkflowRecipient.RecordOwner, Message = "Follow up on the negotiation for {record}", Priority = TaskPriority.High, DueInHours = 48 }
            ]
        },
        new()
        {
            Name = "Flag overdue tasks",
            Description = "Notifies the person responsible when a task passes its due date.",
            Trigger = CrmEventType.TaskOverdue,
            CreatedById = createdById,
            Actions = [new() { Type = WorkflowActionType.Notify, Recipient = WorkflowRecipient.RecordOwner, Message = "Overdue: {record}" }]
        }
    ];
}
