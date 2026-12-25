using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Common;
using NexusCRM.Application.Notifications;
using NexusCRM.Domain.Automation;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Identity;
using NexusCRM.Domain.Tenancy;

namespace NexusCRM.Application.Organizations;

public record MemberDto(
    Guid UserId, string Name, string Email, string? JobTitle, TenantRole Role, bool IsActive, DateTimeOffset JoinedAt,
    IReadOnlyList<string> Teams, bool CanManage);

public record MemberOption(Guid Id, string Name, TenantRole Role);

public record UpdateMemberRequest(TenantRole Role, bool IsActive);

public record InviteMemberRequest(string Email, TenantRole Role);

public record InvitationDto(
    Guid Id, string Email, TenantRole Role, string InvitedBy, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

public class UpdateMemberValidator : AbstractValidator<UpdateMemberRequest>
{
    public UpdateMemberValidator() => RuleFor(x => x.Role).IsInEnum();
}

public class InviteMemberValidator : AbstractValidator<InviteMemberRequest>
{
    public InviteMemberValidator()
    {
        RuleFor(x => x.Email).NotEmpty();
        RuleFor(x => (string?)x.Email).OptionalEmail().OverridePropertyName("Email");
        RuleFor(x => x.Role).IsInEnum();
    }
}

public class MemberService(IAppDbContext db, WorkContext work, TimeProvider clock)
{
    public async Task<IReadOnlyList<MemberDto>> ListAsync(CancellationToken ct)
    {
        var members = await db.Memberships.AsNoTracking()
            .OrderByDescending(m => m.IsActive).ThenBy(m => m.User.FirstName).ThenBy(m => m.User.LastName)
            .Select(m => new
            {
                m.UserId,
                Name = m.User.FirstName + " " + m.User.LastName,
                m.User.Email,
                m.User.JobTitle,
                m.Role,
                m.IsActive,
                m.CreatedAt,
                Teams = db.TeamMembers.Where(t => t.UserId == m.UserId).OrderBy(t => t.Team.Name).Select(t => t.Team.Name).ToList()
            }).ToListAsync(ct);
        return members.Select(m => new MemberDto(
            m.UserId, m.Name, m.Email!, m.JobTitle, m.Role, m.IsActive, m.CreatedAt, m.Teams,
            m.UserId != work.UserId && CanManage(m.Role))).ToList();
    }

    /// <summary>Names for owner and assignee pickers. Available to every member.</summary>
    public async Task<IReadOnlyList<MemberOption>> OptionsAsync(CancellationToken ct) =>
        await db.Memberships.AsNoTracking().Where(m => m.IsActive)
            .OrderBy(m => m.User.FirstName).ThenBy(m => m.User.LastName)
            .Select(m => new MemberOption(m.UserId, m.User.FirstName + " " + m.User.LastName, m.Role)).ToListAsync(ct);

    public async Task UpdateAsync(Guid userId, UpdateMemberRequest request, CancellationToken ct)
    {
        if (userId == work.UserId) throw new DomainException("Ask another administrator to change your own access.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serializes membership changes, so two owners cannot demote each other at the same moment.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM tenants WHERE id = {work.RequiredTenantId} FOR UPDATE", ct);

        var member = await db.Memberships.FirstOrDefaultAsync(m => m.UserId == userId, ct) ?? throw new NotFoundException("Member");
        if (!CanManage(member.Role) || !CanManage(request.Role))
            throw new ForbiddenException("You can only manage people and roles at or below your own level.");

        var losesOwnership = member is { Role: TenantRole.Owner, IsActive: true }
            && (request.Role != TenantRole.Owner || !request.IsActive);
        if (losesOwnership && !await db.Memberships.AnyAsync(
                m => m.UserId != userId && m.Role == TenantRole.Owner && m.IsActive, ct))
            throw new DomainException("An organization needs at least one owner.");

        member.Role = request.Role;
        member.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        if (!request.IsActive)
            await db.Sessions.Where(s => s.UserId == userId && s.ActiveTenantId == work.TenantId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActiveTenantId, (Guid?)null), ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<InvitationDto>> ListInvitationsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.Invitations.AsNoTracking()
            .Where(i => i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now).OrderByDescending(i => i.CreatedAt)
            .Select(i => new InvitationDto(
                i.Id, i.Email, i.Role, i.InvitedBy.FirstName + " " + i.InvitedBy.LastName, i.CreatedAt, i.ExpiresAt))
            .ToListAsync(ct);
    }

    private bool CanManage(TenantRole role) =>
        work.Can(Permission.ManageUsers) && work.Role is { } mine && RolePermissions.CanManage(mine, role);
}

public class InvitationService(
    IAppDbContext db, WorkContext work, UserManager<User> users, SessionService sessions, EmailQueue emails,
    Notifier notifier, ITenantScopeRunner scopes, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);
    private static readonly string[] AnyTenant = [QueryFilters.Tenant];
    private const string Invalid = "This invitation is no longer valid. Ask for a new one.";

    public async Task InviteAsync(InviteMemberRequest request, CancellationToken ct)
    {
        if (work.Role is not { } mine || !RolePermissions.CanManage(mine, request.Role))
            throw new ForbiddenException("You can only invite people to roles at or below your own level.");

        var inviter = await db.Users.FirstAsync(u => u.Id == work.UserId, ct);
        if (!inviter.EmailConfirmed) throw new DomainException("Confirm your own email address before inviting others.");

        var email = request.Email.Trim().ToLowerInvariant();
        var normalized = users.NormalizeEmail(email);
        if (await db.Memberships.AnyAsync(m => m.User.NormalizedEmail == normalized, ct))
            throw new ConflictException("This person is already a member. Reactivate them from the member list if needed.");

        var now = clock.GetUtcNow();
        // A new invitation replaces an older one, so only the latest email works.
        await db.Invitations.Where(i => i.Email == email && i.AcceptedAt == null && i.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, now), ct);

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        db.Invitations.Add(new Invitation
        {
            Email = email,
            Role = request.Role,
            TokenHash = Hash(token),
            InvitedById = inviter.Id,
            ExpiresAt = now + Lifetime
        });
        var organization = await db.Tenants.Where(t => t.Id == work.RequiredTenantId).Select(t => t.Name).FirstAsync(ct);
        emails.Invite(email, organization, inviter.FullName, token);
        await db.SaveChangesAsync(ct);
    }

    public async Task RevokeAsync(Guid id, CancellationToken ct)
    {
        var invitation = await db.Invitations.AsQueryable().FindOrThrowAsync(id, "Invitation", ct);
        invitation.RevokedAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task<InvitationPreview> PreviewAsync(string token, CancellationToken ct)
    {
        var invitation = await FindAsync(token, ct);
        return new InvitationPreview(
            invitation.Tenant.Name, invitation.Email, invitation.Role, invitation.InvitedBy.FullName,
            await users.FindByEmailAsync(invitation.Email) is not null);
    }

    /// <summary>
    /// Joins the organization. A person who already has an account must be signed in to it; holding the link is
    /// enough only to create a new account for the invited address.
    /// </summary>
    public async Task<SessionGrant?> AcceptAsync(AcceptInvitationRequest request, CancellationToken ct)
    {
        var invitation = await FindAsync(request.Token, ct);
        var existing = await users.FindByEmailAsync(invitation.Email);
        if (existing is not null && existing.Id != work.UserId)
            throw new ConflictException($"Sign in as {invitation.Email} to accept this invitation.", "sign-in-required");

        var grant = await scopes.RunAsync(invitation.TenantId, existing?.Id, services =>
            services.GetRequiredService<InvitationService>().JoinAsync(invitation.Id, request, existing?.Id, ct));

        // Someone already signed in keeps their session and moves it to the organization they just joined.
        if (existing is null) return grant;
        await sessions.SwitchOrganizationAsync(invitation.TenantId, ct);
        return null;
    }

    private async Task<SessionGrant?> JoinAsync(
        Guid invitationId, AcceptInvitationRequest request, Guid? existingUserId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        // Claiming the invitation first makes a double click, or two devices, join only once.
        var claimed = await db.Invitations
            .Where(i => i.Id == invitationId && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.AcceptedAt, now), ct);
        if (claimed == 0) throw new DomainException(Invalid);
        var invitation = await db.Invitations.AsNoTracking().FirstAsync(i => i.Id == invitationId, ct);

        var userId = existingUserId ?? await CreateUserAsync(invitation.Email, request);
        if (existingUserId is null) work.SetUser(userId, null);

        var membership = await db.Memberships.FirstOrDefaultAsync(m => m.UserId == userId, ct);
        if (membership is null)
        {
            db.Memberships.Add(new TenantMembership { UserId = userId, Role = invitation.Role });
        }
        else
        {
            membership.Role = invitation.Role;
            membership.IsActive = true;
        }
        await db.SaveChangesAsync(ct);

        var name = await db.Users.Where(u => u.Id == userId).Select(u => u.FirstName + " " + u.LastName).FirstAsync(ct);
        notifier.Notify(invitation.InvitedById, NotificationType.MemberJoined, $"{name} joined the organization", null, null, null);
        await db.SaveChangesAsync(ct);

        var grant = existingUserId is null ? await sessions.StartAsync(userId, invitation.TenantId, persistent: false, ct) : null;
        await transaction.CommitAsync(ct);
        return grant;
    }

    private async Task<Guid> CreateUserAsync(string email, AcceptInvitationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName)
            || string.IsNullOrEmpty(request.Password))
            throw new DomainException("Enter your name and choose a password to create your account.");
        var user = new User
        {
            UserName = email,
            Email = email,
            // The link was only sent to this address, so opening it proves ownership.
            EmailConfirmed = true,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim()
        };
        (await users.CreateAsync(user, request.Password)).ThrowIfFailed();
        return user.Id;
    }

    private async Task<Invitation> FindAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var invitation = await db.Invitations.IgnoreQueryFilters(AnyTenant).AsNoTracking()
            .Include(i => i.Tenant).Include(i => i.InvitedBy).FirstOrDefaultAsync(i => i.TokenHash == hash, ct);
        return invitation is not null && invitation.IsPending(clock.GetUtcNow()) ? invitation : throw new DomainException(Invalid);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
