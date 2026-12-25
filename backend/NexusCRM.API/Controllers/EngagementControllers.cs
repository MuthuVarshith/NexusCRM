using Microsoft.AspNetCore.Mvc;
using NexusCRM.API.Security;
using NexusCRM.Application.Activities;
using NexusCRM.Application.Common;
using NexusCRM.Application.Notifications;
using NexusCRM.Application.Search;
using NexusCRM.Application.Tasks;
using NexusCRM.Domain.Identity;

namespace NexusCRM.API.Controllers;

public record CreatedId(Guid Id);

/// <summary>Timelines: calls, meetings, emails, other interactions and notes.</summary>
[InOrganization]
public class ActivitiesController(ActivityService activities) : ApiController
{
    [HttpGet]
    public Task<PagedResult<TimelineItemDto>> List([FromQuery] TimelineQuery query, CancellationToken ct) => activities.ListAsync(query, ct);

    [HttpPost, HasPermission(Permission.LogActivities)]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveActivityRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, new CreatedId(await activities.CreateActivityAsync(request, ct)));

    [HttpPut("{id:guid}"), HasPermission(Permission.LogActivities)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, SaveActivityRequest request, CancellationToken ct)
    {
        await activities.UpdateActivityAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}"), HasPermission(Permission.LogActivities)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await activities.DeleteActivityAsync(id, ct);
        return NoContent();
    }
}

[HasPermission(Permission.LogActivities)]
public class NotesController(ActivityService activities) : ApiController
{
    [HttpPost]
    [ProducesResponseType<CreatedId>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveNoteRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, new CreatedId(await activities.CreateNoteAsync(request, ct)));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, SaveNoteRequest request, CancellationToken ct)
    {
        await activities.UpdateNoteAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await activities.DeleteNoteAsync(id, ct);
        return NoContent();
    }
}

[HasPermission(Permission.ManageTasks)]
public class TasksController(TaskService tasks) : ApiController
{
    [HttpGet]
    public Task<PagedResult<TaskDto>> List([FromQuery] TaskListQuery query, CancellationToken ct) => tasks.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<TaskDto> Get(Guid id, CancellationToken ct) => tasks.GetAsync(id, ct);

    [HttpPost]
    [ProducesResponseType<TaskDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SaveTaskRequest request, CancellationToken ct)
    {
        var task = await tasks.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, task);
    }

    [HttpPut("{id:guid}")]
    public Task<TaskDto> Update(Guid id, SaveTaskRequest request, CancellationToken ct) => tasks.UpdateAsync(id, request, ct);

    [HttpPut("{id:guid}/completed")]
    public Task<TaskDto> SetCompleted(Guid id, CompleteTaskRequest request, CancellationToken ct) =>
        tasks.SetCompletedAsync(id, request.Completed, ct);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await tasks.DeleteAsync(id, ct);
        return NoContent();
    }
}

public record UnreadCountDto(int Count);

[InOrganization]
public class NotificationsController(NotificationService notifications) : ApiController
{
    [HttpGet]
    public Task<PagedResult<NotificationDto>> List([FromQuery] NotificationListQuery query, CancellationToken ct) =>
        notifications.ListAsync(query, ct);

    [HttpGet("unread-count")]
    public async Task<UnreadCountDto> UnreadCount(CancellationToken ct) => new(await notifications.CountUnreadAsync(ct));

    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await notifications.MarkReadAsync(id, ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await notifications.MarkAllReadAsync(ct);
        return NoContent();
    }
}

[InOrganization]
public class SearchController(SearchService search) : ApiController
{
    [HttpGet]
    public Task<IReadOnlyList<SearchHit>> Search(string? q, CancellationToken ct) => search.SearchAsync(q, ct);
}
