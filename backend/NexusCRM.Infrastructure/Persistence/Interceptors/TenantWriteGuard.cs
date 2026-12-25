using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Common;

namespace NexusCRM.Infrastructure.Persistence.Interceptors;

/// <summary>Stops any save that would write a record of an organization other than the active one.</summary>
public class TenantWriteGuard(WorkContext work) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Check(eventData.Context!);
        return new(result);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Check(eventData.Context!);
        return result;
    }

    private void Check(DbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State is EntityState.Unchanged or EntityState.Detached) continue;

            var property = entry.Property(e => e.TenantId);
            var belongs = work.TenantId is { } tenant && property.CurrentValue == tenant
                && (entry.State == EntityState.Added || property.OriginalValue == tenant);
            if (!belongs)
                throw new TenantIsolationException(
                    $"Blocked a write to {entry.Metadata.ClrType.Name} outside the active organization.");
        }
    }
}

/// <summary>Always a programming error, never something a user can cause, so it surfaces as a server error.</summary>
public class TenantIsolationException(string message) : InvalidOperationException(message);
