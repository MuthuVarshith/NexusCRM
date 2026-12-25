using NexusCRM.Domain.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Domain.Tenancy;

/// <summary>An organization that uses NexusCRM. The root of all business data isolation.</summary>
public class Tenant : Entity, IHasTimestamps, IVersioned
{
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string? Industry { get; set; }
    public string? Website { get; set; }

    /// <summary>All money totals are reported in this currency.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>IANA zone that decides where "today" and "this month" begin on dashboards and reports.</summary>
    public string TimeZone { get; set; } = "UTC";

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; set; }
}

/// <summary>
/// Links a user to an organization with one role. Memberships are deactivated, never removed, because CRM records
/// reference them as owners.
/// </summary>
public class TenantMembership : Entity, ITenantOwned, IHasTimestamps, IAudited
{
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public TenantRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>An organization's change to one role's default permission.</summary>
public class RolePermissionOverride : TenantEntity, IAudited
{
    public TenantRole Role { get; set; }
    public Permission Permission { get; set; }
    public bool IsGranted { get; set; }
}

public class Invitation : Entity, ITenantOwned, IHasTimestamps
{
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public required string Email { get; set; }
    public TenantRole Role { get; set; }

    /// <summary>SHA-256 of the emailed token. The token itself is never stored.</summary>
    public required string TokenHash { get; set; }

    public Guid InvitedById { get; set; }
    public User InvitedBy { get; set; } = null!;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsPending(DateTimeOffset now) => AcceptedAt is null && RevokedAt is null && ExpiresAt > now;
}

public class Team : TenantEntity, IAudited
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    public List<TeamMember> Members { get; } = [];
}

public class TeamMember : TenantEntity
{
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public Guid UserId { get; set; }
    public TenantMembership Member { get; set; } = null!;
    public bool IsLead { get; set; }
}
