using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Application.Notifications;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;

namespace NexusCRM.Application.Tasks;

/// <summary>
/// Sends task reminders and raises the "task overdue" event, once each per due date. Two servers may pick the same
/// task; the version check on save lets only one of them win.
/// </summary>
public class TaskAlertService(IAppDbContext db, EventRecorder events, Notifier notifier, TimeProvider clock)
{
    private const int BatchSize = 200;

    /// <summary>Tasks without a reminder of their own are announced this long before they are due.</summary>
    private static readonly TimeSpan DefaultNotice = TimeSpan.FromHours(1);

    public async Task<int> RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var soon = now + DefaultNotice;

        var approaching = await db.Tasks
            .Where(t => t.CompletedAt == null && t.ReminderSentAt == null && t.DueAt > now
                && (t.ReminderAt <= now || (t.ReminderAt == null && t.DueAt <= soon)))
            .OrderBy(t => t.DueAt).Take(BatchSize).ToListAsync(ct);
        foreach (var task in approaching)
        {
            task.ReminderSentAt = now;
            notifier.Notify(task.AssigneeId, NotificationType.TaskReminder, $"Due soon: {task.Title}", null, RecordType.Task, task.Id);
        }

        var overdue = await db.Tasks
            .Where(t => t.CompletedAt == null && t.OverdueRaisedAt == null && t.DueAt <= now)
            .OrderBy(t => t.DueAt).Take(BatchSize).ToListAsync(ct);
        foreach (var task in overdue)
        {
            task.OverdueRaisedAt = now;
            events.Raise(CrmEventType.TaskOverdue, RecordType.Task, task.Id);
        }

        if (approaching.Count + overdue.Count > 0) await db.SaveChangesAsync(ct);
        return approaching.Count + overdue.Count;
    }
}
