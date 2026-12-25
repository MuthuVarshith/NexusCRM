using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NexusCRM.Application.Notifications;
using NexusCRM.Domain.Automation;

namespace NexusCRM.Infrastructure.Persistence.Interceptors;

/// <summary>Collects notifications while they are saved and pushes them to browsers once they are really committed.</summary>
public class NotificationInterceptor(INotificationPusher pusher) : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private readonly List<Notification> _pending = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _pending.AddRange(eventData.Context!.ChangeTracker.Entries<Notification>()
            .Where(e => e.State == EntityState.Added).Select(e => e.Entity));
        return new(result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        // Inside an explicit transaction the commit below is what counts.
        if (eventData.Context!.Database.CurrentTransaction is null) await FlushAsync(cancellationToken);
        return result;
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return Task.CompletedTask;
    }

    public Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
        FlushAsync(cancellationToken);

    public Task TransactionRolledBackAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return Task.CompletedTask;
    }

    private async Task FlushAsync(CancellationToken ct)
    {
        if (_pending.Count == 0) return;
        var ready = _pending.ToList();
        _pending.Clear();
        await pusher.PushAsync(ready, ct);
    }
}
