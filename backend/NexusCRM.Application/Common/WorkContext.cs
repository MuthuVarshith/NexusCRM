using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Common;

/// <summary>
/// Who is acting, and for which organization, during one request or one unit of background work.
/// The organization can be set once per scope: a scope that could change organization halfway could write one
/// organization's tracked data into another.
/// </summary>
public sealed class WorkContext
{
    private static readonly IReadOnlySet<Permission> NoPermissions = new HashSet<Permission>();

    public Guid? UserId { get; private set; }
    public Guid? SessionId { get; private set; }
    public Guid? TenantId { get; private set; }
    public TenantRole? Role { get; private set; }
    public IReadOnlySet<Permission> Permissions { get; private set; } = NoPermissions;
    public string? CorrelationId { get; set; }

    /// <summary>How many workflow steps led to the current work. Zero for anything a person did.</summary>
    public int EventDepth { get; set; }

    public Guid RequiredUserId => UserId ?? throw new InvalidOperationException("No user in the current scope.");
    public Guid RequiredTenantId => TenantId ?? throw new InvalidOperationException("No organization in the current scope.");

    public bool Can(Permission permission) => Permissions.Contains(permission);

    public void Require(Permission permission)
    {
        if (!Can(permission)) throw new ForbiddenException();
    }

    public void SetUser(Guid userId, Guid? sessionId)
    {
        UserId = userId;
        SessionId = sessionId;
    }

    public void SetTenant(Guid tenantId)
    {
        if (TenantId is not null && TenantId != tenantId)
            throw new InvalidOperationException("The organization cannot change inside a scope.");
        TenantId = tenantId;
    }

    public void SetMembership(Guid tenantId, TenantRole role, IReadOnlySet<Permission> permissions)
    {
        SetTenant(tenantId);
        Role = role;
        Permissions = permissions;
    }
}
