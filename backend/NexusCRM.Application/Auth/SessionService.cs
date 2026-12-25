using Microsoft.EntityFrameworkCore;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Auth;

public record ClientInfo(string? IpAddress, string? UserAgent);

/// <summary>Creates, resolves and revokes signed-in browser sessions.</summary>
public class SessionService(IAppDbContext db, WorkContext work, ClientInfo client, TimeProvider clock)
{
    public static readonly TimeSpan PersistentLifetime = TimeSpan.FromDays(14);
    public static readonly TimeSpan BrowserLifetime = TimeSpan.FromHours(12);
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(5);
    private static readonly string[] AnyTenant = [QueryFilters.Tenant];

    public async Task<SessionGrant> StartAsync(Guid userId, Guid? preferredTenantId, bool persistent, CancellationToken ct)
    {
        var tenantId = preferredTenantId ?? await DefaultTenantAsync(userId, ct);
        var now = clock.GetUtcNow();
        var session = new UserSession
        {
            UserId = userId,
            ActiveTenantId = tenantId,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + (persistent ? PersistentLifetime : BrowserLifetime),
            IpAddress = client.IpAddress,
            UserAgent = client.UserAgent is { Length: > 400 } ua ? ua[..400] : client.UserAgent
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(ct);
        return new SessionGrant(userId, session.Id, persistent);
    }

    /// <summary>
    /// Fills the work context from the session row. Runs on every request, so signing out elsewhere, losing a
    /// membership or a role change takes effect on the next call. The organization comes from the server-side
    /// session and is only accepted together with an active membership.
    /// </summary>
    /// <returns>False when the session is no longer valid.</returns>
    public async Task<bool> ResolveAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var found = await db.Sessions
            .Where(s => s.Id == sessionId && s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
            .Select(s => new
            {
                Session = s,
                Membership = db.Memberships.IgnoreQueryFilters(AnyTenant)
                    .Where(m => m.UserId == userId && m.TenantId == s.ActiveTenantId && m.IsActive)
                    .Select(m => new { m.TenantId, m.Role }).FirstOrDefault()
            })
            .FirstOrDefaultAsync(ct);
        if (found is null) return false;

        work.SetUser(userId, sessionId);
        if (found.Membership is { } membership)
        {
            work.SetTenant(membership.TenantId);
            var overrides = await db.RolePermissionOverrides.Where(o => o.Role == membership.Role)
                .Select(o => new { o.Permission, o.IsGranted }).ToListAsync(ct);
            work.SetMembership(membership.TenantId, membership.Role,
                RolePermissions.Effective(membership.Role, overrides.Select(o => (o.Permission, o.IsGranted))));
        }

        if (now - found.Session.LastSeenAt > TouchInterval)
        {
            var lifetime = found.Session.ExpiresAt - found.Session.LastSeenAt;
            await db.Sessions.Where(s => s.Id == sessionId).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.LastSeenAt, now).SetProperty(x => x.ExpiresAt, now + lifetime), ct);
        }
        return true;
    }

    public async Task<IReadOnlyList<SessionDto>> ListAsync(CancellationToken ct)
    {
        var (me, current, now) = (work.RequiredUserId, work.SessionId, clock.GetUtcNow());
        return await db.Sessions.AsNoTracking()
            .Where(s => s.UserId == me && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => new SessionDto(s.Id, s.IpAddress, s.UserAgent, s.CreatedAt, s.LastSeenAt, s.Id == current))
            .ToListAsync(ct);
    }

    public async Task RevokeAsync(Guid sessionId, CancellationToken ct)
    {
        var me = work.RequiredUserId;
        if (await RevokeWhereAsync(db.Sessions.Where(s => s.UserId == me && s.Id == sessionId), ct) == 0)
            throw new NotFoundException("Session");
    }

    public Task RevokeAllAsync(Guid userId, Guid? exceptSessionId, CancellationToken ct) =>
        RevokeWhereAsync(db.Sessions.Where(s => s.UserId == userId && s.Id != exceptSessionId), ct);

    /// <summary>The database confirms the membership in the same statement that switches the session.</summary>
    public async Task SwitchOrganizationAsync(Guid tenantId, CancellationToken ct)
    {
        var me = work.RequiredUserId;
        var updated = await db.Sessions
            .Where(s => s.Id == work.SessionId && s.UserId == me
                && db.Memberships.IgnoreQueryFilters(AnyTenant).Any(m => m.TenantId == tenantId && m.UserId == me && m.IsActive))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActiveTenantId, tenantId), ct);
        // The same answer for "does not exist" and "not a member", so organization ids cannot be probed.
        if (updated == 0) throw new NotFoundException("Organization");
    }

    private Task<int> RevokeWhereAsync(IQueryable<UserSession> sessions, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return sessions.Where(s => s.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
    }

    /// <summary>The organization used last, as long as the membership is still active.</summary>
    private async Task<Guid?> DefaultTenantAsync(Guid userId, CancellationToken ct) =>
        await db.Memberships.IgnoreQueryFilters(AnyTenant)
            .Where(m => m.UserId == userId && m.IsActive)
            .OrderByDescending(m => db.Sessions
                .Where(s => s.UserId == userId && s.ActiveTenantId == m.TenantId).Max(s => (DateTimeOffset?)s.LastSeenAt)
                ?? DateTimeOffset.MinValue)
            .ThenBy(m => m.CreatedAt)
            .Select(m => (Guid?)m.TenantId).FirstOrDefaultAsync(ct);
}
