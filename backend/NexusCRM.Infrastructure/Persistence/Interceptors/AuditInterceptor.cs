using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Crm;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Sets timestamps and writes the audit log as part of every save. Because it sits below the services, a new feature
/// is audited without anyone having to remember it.
/// </summary>
public class AuditInterceptor(WorkContext work, TimeProvider clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> Ignored =
    [
        nameof(Entity.Id), nameof(ITenantOwned.TenantId), nameof(IHasTimestamps.CreatedAt), nameof(IHasTimestamps.UpdatedAt),
        nameof(IVersioned.Version), nameof(ISoftDeletable.DeletedAt), nameof(Deal.StageChangedAt), nameof(Deal.BoardPosition),
        nameof(Deal.PipelineId), nameof(CrmTask.ReminderSentAt), nameof(CrmTask.OverdueRaisedAt), "SearchText"
    ];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context!);
        return new(result);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context!);
        return result;
    }

    private void Apply(DbContext context)
    {
        var now = clock.GetUtcNow();
        foreach (var entry in context.ChangeTracker.Entries<IHasTimestamps>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAt == default) entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }

        var logs = context.ChangeTracker.Entries<IAudited>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => Describe(e, now)).OfType<AuditLog>().ToList();
        context.AddRange(logs);
    }

    private AuditLog? Describe(EntityEntry entry, DateTimeOffset now)
    {
        var changes = Changes(entry);
        var action = Action(entry);
        if (action == "Updated" && changes.Count == 0) return null;

        return new AuditLog
        {
            TenantId = work.RequiredTenantId,
            UserId = work.UserId,
            Action = action,
            EntityType = entry.Entity is CrmTask ? "Task" : entry.Metadata.ClrType.Name,
            // Membership changes are filed under the person, which is what readers look for.
            EntityId = entry.Entity is TenantMembership m ? m.UserId : ((Entity)entry.Entity).Id,
            Metadata = changes.Count == 0 ? null : JsonSerializer.Serialize(changes),
            CorrelationId = work.CorrelationId,
            OccurredAt = now
        };
    }

    private static string Action(EntityEntry entry)
    {
        if (entry.State == EntityState.Added) return "Created";
        if (entry.State == EntityState.Deleted) return "Deleted";
        bool Changed(string name) => entry.Metadata.FindProperty(name) is not null && entry.Property(name).IsModified;

        if (Changed(nameof(ISoftDeletable.DeletedAt))) return "Deleted";
        if (entry.Entity is Lead { Status: LeadStatus.Converted } && Changed(nameof(Lead.Status))) return "Converted";
        if (Changed(nameof(Deal.StageId))) return "StageChanged";
        if (Changed(nameof(Lead.OwnerId)) || Changed(nameof(CrmTask.AssigneeId))) return "Assigned";
        if (Changed(nameof(Lead.Status))) return "StatusChanged";
        if (Changed(nameof(CrmTask.CompletedAt))) return ((CrmTask)entry.Entity).CompletedAt is null ? "Reopened" : "Completed";
        return "Updated";
    }

    private static Dictionary<string, Dictionary<string, string?>> Changes(EntityEntry entry)
    {
        var changes = new Dictionary<string, Dictionary<string, string?>>();
        if (entry.State == EntityState.Deleted) return changes;

        var properties = entry.Properties.Concat(entry.ComplexProperties.SelectMany(c => c.Properties));
        foreach (var property in properties)
        {
            if (Ignored.Contains(property.Metadata.Name)) continue;
            var after = Format(property.CurrentValue);
            var before = entry.State == EntityState.Added ? null : Format(property.OriginalValue);
            if (before == after) continue;
            changes[property.Metadata.Name] = entry.State == EntityState.Added
                ? new() { ["to"] = after }
                : new() { ["from"] = before, ["to"] = after };
        }
        return changes;
    }

    private static string? Format(object? value) => value switch
    {
        null => null,
        string s => s.Length > 500 ? s[..500] + "…" : s,
        DateTimeOffset d => d.ToString("O", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("O", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        System.Collections.ICollection c => $"{c.Count} items",
        _ => value.ToString()
    };
}
