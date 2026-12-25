using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;

namespace NexusCRM.Application.Notifications;

public record NotificationDto(
    Guid Id, NotificationType Type, string Title, string? Body, RecordType? RecordType, Guid? RecordId,
    DateTimeOffset CreatedAt, DateTimeOffset? ReadAt)
{
    public static NotificationDto From(Notification n) =>
        new(n.Id, n.Type, n.Title, n.Body, n.RecordType, n.RecordId, n.CreatedAt, n.ReadAt);
}

/// <summary>Delivers a saved notification to the browsers its recipient has open.</summary>
public interface INotificationPusher
{
    Task PushAsync(IReadOnlyCollection<Notification> notifications, CancellationToken ct);
}

/// <summary>
/// Adds notifications to the current unit of work. The database layer pushes them to browsers after the commit,
/// so nobody is told about a change that was rolled back.
/// </summary>
public class Notifier(IAppDbContext db, WorkContext work, TimeProvider clock)
{
    public void Notify(Guid? userId, NotificationType type, string title, string? body, RecordType? recordType, Guid? recordId)
    {
        // People are not told about things they just did themselves.
        if (userId is null || (userId == work.UserId && work.EventDepth == 0)) return;

        db.Notifications.Add(new Notification
        {
            TenantId = work.RequiredTenantId,
            UserId = userId.Value,
            Type = type,
            Title = title.Length > 200 ? title[..200] : title,
            Body = body,
            RecordType = recordType,
            RecordId = recordId,
            CreatedAt = clock.GetUtcNow()
        });
    }
}

public class NotificationListQuery : ListQuery
{
    public bool UnreadOnly { get; set; }
}

public class NotificationService(IAppDbContext db, WorkContext work, TimeProvider clock)
{
    private IQueryable<Notification> Mine()
    {
        var me = work.RequiredUserId;
        return db.Notifications.Where(n => n.UserId == me);
    }

    public Task<PagedResult<NotificationDto>> ListAsync(NotificationListQuery query, CancellationToken ct) =>
        Mine().AsNoTracking()
            .WhereIf(query.UnreadOnly, n => n.ReadAt == null)
            .OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id)
            .Select(n => new NotificationDto(
                n.Id, n.Type, n.Title, n.Body, n.RecordType, n.RecordId, n.CreatedAt, n.ReadAt))
            .ToPagedAsync(query, ct);

    public Task<int> CountUnreadAsync(CancellationToken ct) => Mine().CountAsync(n => n.ReadAt == null, ct);

    public async Task MarkReadAsync(Guid id, CancellationToken ct)
    {
        var notification = await Mine().FindOrThrowAsync(id, "Notification", ct);
        notification.ReadAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public Task MarkAllReadAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return Mine().Where(n => n.ReadAt == null).ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
    }
}
