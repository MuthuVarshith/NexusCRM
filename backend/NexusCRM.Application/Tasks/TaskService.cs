using System.Linq.Expressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Activities;
using NexusCRM.Application.Common;
using NexusCRM.Application.Notifications;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;

namespace NexusCRM.Application.Tasks;

public enum TaskFilter { Open, Overdue, DueToday, Completed }

public record TaskDto(
    Guid Id, string Title, string? Description, TaskPriority Priority, DateTimeOffset? DueAt, DateTimeOffset? ReminderAt,
    DateTimeOffset? CompletedAt, bool IsOverdue, PersonDto? Assignee, IReadOnlyList<RecordLinkDto> Links,
    DateTimeOffset CreatedAt, uint Version);

public class TaskListQuery : ListQuery
{
    public TaskFilter? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public Guid? AssigneeId { get; set; }
    public Guid? LeadId { get; set; }
    public Guid? ContactId { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? DealId { get; set; }
    public DateTimeOffset? DueFrom { get; set; }
    public DateTimeOffset? DueTo { get; set; }
}

public record SaveTaskRequest(
    string Title, string? Description, TaskPriority Priority, DateTimeOffset? DueAt, DateTimeOffset? ReminderAt,
    Guid? AssigneeId, Guid? LeadId, Guid? ContactId, Guid? CompanyId, Guid? DealId, uint Version);

public record CompleteTaskRequest(bool Completed);

public class CompleteTaskValidator : AbstractValidator<CompleteTaskRequest>;

public class SaveTaskValidator : AbstractValidator<SaveTaskRequest>
{
    public SaveTaskValidator()
    {
        RuleFor(x => x.Title).RequiredText();
        RuleFor(x => x.Description).OptionalText(4000);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.ReminderAt).LessThanOrEqualTo(x => x.DueAt)
            .When(x => x.ReminderAt is not null && x.DueAt is not null)
            .WithMessage("The reminder must be before the due date.");
    }
}

public class TaskService(
    IAppDbContext db, RecordAccess access, WorkContext work, TenantClock tenantClock, EventRecorder events,
    Notifier notifier, TimeProvider clock)
{
    private static readonly SortMap<CrmTask> Sorts = new("dueAt")
    {
        ["dueAt"] = t => t.DueAt,
        ["priority"] = t => t.Priority,
        ["createdAt"] = t => t.CreatedAt,
        ["title"] = t => t.Title,
        ["completedAt"] = t => t.CompletedAt
    };

    public async Task<PagedResult<TaskDto>> ListAsync(TaskListQuery query, CancellationToken ct)
    {
        var today = await tenantClock.TodayAsync(ct);
        var page = await Sorts.Apply(Filter(query, today), query.Sort).ThenBy(t => t.Id)
            .Select(ToRow).ToPagedAsync(query, ct);
        return new(page.Items.Select(ToDto).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<TaskDto> GetAsync(Guid id, CancellationToken ct) =>
        ToDto(await access.Tasks().AsNoTracking().Where(t => t.Id == id).Select(ToRow).FirstOrDefaultAsync(ct)
              ?? throw new NotFoundException("Task"));

    public async Task<TaskDto> CreateAsync(SaveTaskRequest request, CancellationToken ct)
    {
        var task = new CrmTask { Title = "", CreatedById = work.RequiredUserId };
        await ApplyAsync(task, request, request.AssigneeId ?? work.RequiredUserId, ct);
        db.Tasks.Add(task);
        await db.SaveChangesAsync(ct);
        return await GetAsync(task.Id, ct);
    }

    public async Task<TaskDto> UpdateAsync(Guid id, SaveTaskRequest request, CancellationToken ct)
    {
        var task = await access.Tasks().FindOrThrowAsync(id, "Task", ct);
        task.EnsureVersion(request.Version);
        await ApplyAsync(task, request, request.AssigneeId, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<TaskDto> SetCompletedAsync(Guid id, bool completed, CancellationToken ct)
    {
        var task = await access.Tasks().FindOrThrowAsync(id, "Task", ct);
        if (completed && task.CompletedAt is null)
        {
            task.Complete(clock.GetUtcNow());
            events.Raise(CrmEventType.TaskCompleted, RecordType.Task, id);
        }
        else if (!completed)
        {
            task.Reopen();
        }
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var task = await access.Tasks().FindOrThrowAsync(id, "Task", ct);
        task.DeletedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    private IQueryable<CrmTask> Filter(TaskListQuery q, (DateTimeOffset Start, DateTimeOffset End) today)
    {
        var now = clock.GetUtcNow();
        var tasks = q.Status switch
        {
            TaskFilter.Open => access.Tasks().Where(t => t.CompletedAt == null),
            TaskFilter.Overdue => access.Tasks().Where(t => t.CompletedAt == null && t.DueAt < now),
            TaskFilter.DueToday => access.Tasks()
                .Where(t => t.CompletedAt == null && t.DueAt >= today.Start && t.DueAt < today.End),
            TaskFilter.Completed => access.Tasks().Where(t => t.CompletedAt != null),
            _ => access.Tasks()
        };
        return tasks.AsNoTracking()
            .MatchingSearch(q.Search)
            .WhereIf(q.Priority is not null, t => t.Priority == q.Priority)
            .WhereIf(q.AssigneeId is not null, t => t.AssigneeId == q.AssigneeId)
            .WhereIf(q.LeadId is not null, t => t.LeadId == q.LeadId)
            .WhereIf(q.ContactId is not null, t => t.ContactId == q.ContactId)
            .WhereIf(q.CompanyId is not null, t => t.CompanyId == q.CompanyId)
            .WhereIf(q.DealId is not null, t => t.DealId == q.DealId)
            .WhereIf(q.DueFrom is not null, t => t.DueAt >= q.DueFrom)
            .WhereIf(q.DueTo is not null, t => t.DueAt < q.DueTo);
    }

    private async Task ApplyAsync(CrmTask task, SaveTaskRequest request, Guid? assigneeId, CancellationToken ct)
    {
        task.Title = request.Title.Trim();
        task.Description = Text.Clean(request.Description);
        task.Priority = request.Priority;
        task.Schedule(request.DueAt?.ToUniversalTime(), request.ReminderAt?.ToUniversalTime());

        var linksChanged = task.LeadId != request.LeadId || task.ContactId != request.ContactId
            || task.CompanyId != request.CompanyId || task.DealId != request.DealId;
        if (linksChanged)
        {
            task.LeadId = request.LeadId;
            task.ContactId = request.ContactId;
            task.CompanyId = request.CompanyId;
            task.DealId = request.DealId;
            await access.EnsureLinksVisibleAsync(task, ct);
        }

        if (task.AssigneeId == assigneeId) return;
        if (assigneeId is { } assignee) await access.EnsureActiveMemberAsync(assignee, ct);
        task.AssigneeId = assigneeId;
        notifier.Notify(assigneeId, NotificationType.TaskAssigned, $"New task: {task.Title}", null, RecordType.Task, task.Id);
    }

    private sealed record Row(
        Guid Id, string Title, string? Description, TaskPriority Priority, DateTimeOffset? DueAt, DateTimeOffset? ReminderAt,
        DateTimeOffset? CompletedAt, PersonDto? Assignee, PersonDto? Lead, PersonDto? Contact, PersonDto? Company,
        PersonDto? Deal, DateTimeOffset CreatedAt, uint Version);

    private static readonly Expression<Func<CrmTask, Row>> ToRow = t => new Row(
        t.Id, t.Title, t.Description, t.Priority, t.DueAt, t.ReminderAt, t.CompletedAt,
        t.Assignee == null ? null : new PersonDto(t.Assignee.UserId, t.Assignee.User.FirstName + " " + t.Assignee.User.LastName),
        t.Lead == null ? null : new PersonDto(t.Lead.Id, t.Lead.FirstName + " " + t.Lead.LastName),
        t.Contact == null ? null : new PersonDto(t.Contact.Id, t.Contact.FirstName + " " + t.Contact.LastName),
        t.Company == null ? null : new PersonDto(t.Company.Id, t.Company.Name),
        t.Deal == null ? null : new PersonDto(t.Deal.Id, t.Deal.Name),
        t.CreatedAt, t.Version);

    private TaskDto ToDto(Row t)
    {
        var links = new List<RecordLinkDto>();
        void Link(RecordType type, PersonDto? record) { if (record is not null) links.Add(new(type, record.Id, record.Name)); }
        Link(RecordType.Lead, t.Lead);
        Link(RecordType.Contact, t.Contact);
        Link(RecordType.Company, t.Company);
        Link(RecordType.Deal, t.Deal);
        return new TaskDto(t.Id, t.Title, t.Description, t.Priority, t.DueAt, t.ReminderAt, t.CompletedAt,
            t.CompletedAt is null && t.DueAt < clock.GetUtcNow(), t.Assignee, links, t.CreatedAt, t.Version);
    }
}
