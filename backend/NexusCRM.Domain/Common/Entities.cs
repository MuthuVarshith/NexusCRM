namespace NexusCRM.Domain.Common;

/// <summary>Marks a record that belongs to exactly one organization and must never be visible to another.</summary>
public interface ITenantOwned
{
    Guid TenantId { get; set; }
}

public interface IHasTimestamps
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Records are archived rather than removed, so history and related records keep their references.</summary>
public interface ISoftDeletable
{
    DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>Optimistic concurrency, backed by PostgreSQL's <c>xmin</c> system column.</summary>
public interface IVersioned
{
    uint Version { get; set; }
}

/// <summary>Create, update and delete of these entities are written to the audit log automatically.</summary>
public interface IAudited;

public abstract class Entity
{
    /// <summary>UUIDv7: time-ordered, so primary-key indexes stay compact under insert load.</summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();
}

public abstract class TenantEntity : Entity, ITenantOwned, IHasTimestamps
{
    public Guid TenantId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Base for the main CRM records: tenant-owned, audited, archived on delete, concurrency-checked.</summary>
public abstract class CrmRecord : TenantEntity, ISoftDeletable, IVersioned, IAudited
{
    public DateTimeOffset? DeletedAt { get; set; }
    public uint Version { get; set; }
}
