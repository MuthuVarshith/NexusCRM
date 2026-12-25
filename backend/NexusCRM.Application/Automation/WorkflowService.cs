using System.Globalization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Automation;

public record ConditionDto(string Field, ConditionOperator Operator, string? Value);

public record ActionDto(
    WorkflowActionType Type, WorkflowRecipient Recipient, Guid? UserId, string? Message, TaskPriority Priority, int DueInHours);

public record WorkflowDto(
    Guid Id, string Name, string? Description, CrmEventType Trigger, IReadOnlyList<ConditionDto> Conditions,
    IReadOnlyList<ActionDto> Actions, bool IsActive, string CreatedBy, DateTimeOffset CreatedAt,
    int RunCount, DateTimeOffset? LastRunAt);

public record SaveWorkflowRequest(
    string Name, string? Description, CrmEventType Trigger, IReadOnlyList<ConditionDto> Conditions,
    IReadOnlyList<ActionDto> Actions, bool IsActive);

public record SetWorkflowActiveRequest(bool IsActive);

public record WorkflowExecutionDto(
    Guid Id, RecordType RecordType, Guid RecordId, string RecordName, WorkflowExecutionStatus Status, int Attempts,
    string? Summary, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);

public record TriggerDto(CrmEventType Trigger, IReadOnlyList<string> Fields);

public class SetWorkflowActiveValidator : AbstractValidator<SetWorkflowActiveRequest>;

public class SaveWorkflowValidator : AbstractValidator<SaveWorkflowRequest>
{
    public SaveWorkflowValidator()
    {
        RuleFor(x => x.Name).RequiredText(120);
        RuleFor(x => x.Description).OptionalText(500);
        RuleFor(x => x.Trigger).IsInEnum();
        RuleFor(x => x.Conditions).NotNull().Must(c => c is null || c.Count <= 10).WithMessage("Use up to 10 conditions.");
        RuleForEach(x => x.Conditions).Must((workflow, c) => WorkflowFields.For(workflow.Trigger).Contains(c.Field))
            .WithMessage("This field is not available for the chosen trigger.")
            .ChildRules(c =>
            {
                c.RuleFor(x => x.Operator).IsInEnum();
                c.RuleFor(x => x.Value).NotEmpty().MaximumLength(200)
                    .When(x => x.Operator is not (ConditionOperator.IsEmpty or ConditionOperator.IsNotEmpty));
                c.RuleFor(x => x.Value)
                    .Must(v => decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                    .When(x => x.Operator is ConditionOperator.GreaterThan or ConditionOperator.LessThan)
                    .WithMessage("Enter a number to compare with.");
            });
        RuleFor(x => x.Actions).NotEmpty().WithMessage("Add at least one action.")
            .Must(a => a is null || a.Count <= 10).WithMessage("Use up to 10 actions.");
        RuleForEach(x => x.Actions).ChildRules(a =>
        {
            a.RuleFor(x => x.Type).IsInEnum();
            a.RuleFor(x => x.Recipient).IsInEnum();
            a.RuleFor(x => x.Priority).IsInEnum();
            a.RuleFor(x => x.UserId).NotNull().When(x => x.Recipient == WorkflowRecipient.SpecificUser)
                .WithMessage("Choose a person.");
            a.RuleFor(x => x.Message).NotEmpty().When(x => x.Type != WorkflowActionType.AssignOwner)
                .WithMessage("Enter the text to use.").MaximumLength(150);
            a.RuleFor(x => x.DueInHours).InclusiveBetween(1, 24 * 90).When(x => x.Type == WorkflowActionType.CreateTask);
            a.RuleFor(x => x.Recipient)
                .Must(r => r is WorkflowRecipient.SpecificUser or WorkflowRecipient.LeastBusyRepresentative)
                .When(x => x.Type == WorkflowActionType.AssignOwner)
                .WithMessage("Assign to a specific person or to the least busy representative.");
        });
    }
}

public class WorkflowService(IAppDbContext db, RecordAccess access, WorkContext work, TimeProvider clock)
{
    public static IReadOnlyList<TriggerDto> Triggers { get; } =
        Enum.GetValues<CrmEventType>().Select(t => new TriggerDto(t, WorkflowFields.For(t))).ToList();

    public async Task<IReadOnlyList<WorkflowDto>> ListAsync(CancellationToken ct)
    {
        var workflows = await db.Workflows.AsNoTracking().OrderBy(w => w.Name)
            .Select(w => new
            {
                Workflow = w,
                CreatedBy = w.CreatedBy.User.FirstName + " " + w.CreatedBy.User.LastName,
                Runs = db.WorkflowExecutions.Count(e => e.WorkflowId == w.Id && e.Status == WorkflowExecutionStatus.Succeeded),
                LastRun = db.WorkflowExecutions.Where(e => e.WorkflowId == w.Id && e.Status == WorkflowExecutionStatus.Succeeded)
                    .Max(e => e.CompletedAt)
            }).ToListAsync(ct);

        return workflows.Select(x => new WorkflowDto(
            x.Workflow.Id, x.Workflow.Name, x.Workflow.Description, x.Workflow.Trigger,
            x.Workflow.Conditions.Select(c => new ConditionDto(c.Field, c.Operator, c.Value)).ToList(),
            x.Workflow.Actions.Select(a => new ActionDto(a.Type, a.Recipient, a.UserId, a.Message, a.Priority, a.DueInHours)).ToList(),
            x.Workflow.IsActive, x.CreatedBy, x.Workflow.CreatedAt, x.Runs, x.LastRun)).ToList();
    }

    public async Task<Guid> CreateAsync(SaveWorkflowRequest request, CancellationToken ct)
    {
        var workflow = new Workflow { Name = "", CreatedById = work.RequiredUserId };
        await ApplyAsync(workflow, request, ct);
        db.Workflows.Add(workflow);
        await db.SaveChangesAsync(ct);
        return workflow.Id;
    }

    public async Task UpdateAsync(Guid id, SaveWorkflowRequest request, CancellationToken ct)
    {
        var workflow = await db.Workflows.AsQueryable().FindOrThrowAsync(id, "Workflow", ct);
        await ApplyAsync(workflow, request, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var workflow = await db.Workflows.AsQueryable().FindOrThrowAsync(id, "Workflow", ct);
        workflow.IsActive = isActive;
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var workflow = await db.Workflows.AsQueryable().FindOrThrowAsync(id, "Workflow", ct);
        workflow.DeletedAt = clock.GetUtcNow();
        workflow.IsActive = false;
        await db.SaveChangesAsync(ct);
    }

    public Task<PagedResult<WorkflowExecutionDto>> ExecutionsAsync(Guid id, ListQuery query, CancellationToken ct) =>
        db.WorkflowExecutions.AsNoTracking().Where(e => e.WorkflowId == id)
            .OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id)
            .Select(e => new WorkflowExecutionDto(
                e.Id, e.RecordType, e.RecordId, e.RecordName, e.Status, e.Attempts, e.Summary, e.CreatedAt, e.CompletedAt))
            .ToPagedAsync(query, ct);

    private async Task ApplyAsync(Workflow workflow, SaveWorkflowRequest request, CancellationToken ct)
    {
        foreach (var userId in request.Actions.Select(a => a.UserId).OfType<Guid>().Distinct())
            await access.EnsureActiveMemberAsync(userId, ct);

        workflow.Name = request.Name.Trim();
        workflow.Description = Text.Clean(request.Description);
        workflow.Trigger = request.Trigger;
        workflow.IsActive = request.IsActive;
        workflow.Conditions = request.Conditions
            .Select(c => new WorkflowCondition { Field = c.Field, Operator = c.Operator, Value = Text.Clean(c.Value) }).ToList();
        workflow.Actions = request.Actions.Select(a => new WorkflowAction
        {
            Type = a.Type,
            Recipient = a.Recipient,
            UserId = a.Recipient == WorkflowRecipient.SpecificUser ? a.UserId : null,
            Message = Text.Clean(a.Message),
            Priority = a.Priority,
            DueInHours = a.DueInHours
        }).ToList();
    }
}

public class ExecutionListQuery : ListQuery;
