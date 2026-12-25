using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;

namespace NexusCRM.Application.Common;

/// <summary>Adds business events to the current unit of work. They are saved, or lost, together with the change itself.</summary>
public class EventRecorder(IAppDbContext db, WorkContext work, TimeProvider clock)
{
    public void Raise(CrmEventType type, RecordType recordType, Guid recordId)
    {
        var now = clock.GetUtcNow();
        db.OutboxEvents.Add(new OutboxEvent
        {
            TenantId = work.RequiredTenantId,
            Type = type,
            RecordType = recordType,
            RecordId = recordId,
            ActorId = work.UserId,
            Depth = work.EventDepth,
            CreatedAt = now,
            NextAttemptAt = now
        });
    }
}
