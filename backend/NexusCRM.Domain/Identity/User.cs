using Microsoft.AspNetCore.Identity;
using NexusCRM.Domain.Common;

namespace NexusCRM.Domain.Identity;

/// <summary>A person who can sign in. Users are global; what they can see is decided by their memberships.</summary>
public class User : IdentityUser<Guid>, IHasTimestamps
{
    public User() => Id = Guid.CreateVersion7();

    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string? JobTitle { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public string FullName => $"{FirstName} {LastName}";
}

/// <summary>
/// A signed-in browser. The cookie only carries this id; the active organization and revocation state live here,
/// so both can change without trusting anything the client sends.
/// </summary>
public class UserSession : Entity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid? ActiveTenantId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}
