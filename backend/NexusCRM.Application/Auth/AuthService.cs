using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexusCRM.Application.Common;
using NexusCRM.Application.Organizations;
using NexusCRM.Domain.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Auth;

public class AuthService(
    IAppDbContext db, UserManager<User> users, SessionService sessions, EmailQueue emails, WorkContext work,
    ITenantScopeRunner scopes)
{
    private static readonly string[] AnyTenant = [QueryFilters.Tenant];

    /// <summary>Verified against when an account does not exist, so both cases take equally long.</summary>
    private static readonly string DecoyHash =
        new PasswordHasher<User>().HashPassword(null!, Guid.NewGuid().ToString());

    public Task<SessionGrant> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var tenantId = Guid.CreateVersion7();
        return scopes.RunAsync(tenantId, null, services =>
            services.GetRequiredService<OrganizationProvisioner>().RegisterAsync(tenantId, request, ct));
    }

    public async Task<SessionGrant> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        const string invalid = "The email or password is incorrect.";
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(null!, DecoyHash, request.Password);
            throw new AuthenticationFailedException(invalid);
        }
        if (await users.IsLockedOutAsync(user))
            throw new AuthenticationFailedException("Too many failed attempts. Try again in 15 minutes, or reset your password.");
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            throw new AuthenticationFailedException(invalid);
        }

        await users.ResetAccessFailedCountAsync(user);
        return await sessions.StartAsync(user.Id, null, request.RememberMe, ct);
    }

    public async Task LogoutAsync(CancellationToken ct)
    {
        if (work.SessionId is { } session) await sessions.RevokeAsync(session, ct);
    }

    public async Task<CurrentUserDto> GetCurrentUserAsync(CancellationToken ct)
    {
        var me = work.RequiredUserId;
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == me, ct);
        var organizations = await db.Memberships.IgnoreQueryFilters(AnyTenant).AsNoTracking()
            .Where(m => m.UserId == me && m.IsActive).OrderBy(m => m.Tenant.Name)
            .Select(m => new OrganizationSummary(m.TenantId, m.Tenant.Name, m.Role)).ToListAsync(ct);
        var settings = await db.Tenants.Where(t => t.Id == work.TenantId)
            .Select(t => new { t.Currency, t.TimeZone }).FirstOrDefaultAsync(ct);

        return new CurrentUserDto(
            user.Id, user.Email!, user.EmailConfirmed, user.FirstName, user.LastName, user.JobTitle, user.PhoneNumber,
            organizations.FirstOrDefault(o => o.Id == work.TenantId), settings?.Currency, settings?.TimeZone,
            work.Permissions.Order().ToList(), organizations);
    }

    /// <summary>Always succeeds from the caller's point of view, so it does not reveal who has an account.</summary>
    public async Task ForgotPasswordAsync(string email, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null) return;
        emails.ResetPassword(user.Email!, user.FirstName, await users.GeneratePasswordResetTokenAsync(user));
        await db.SaveChangesAsync(ct);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        const string invalid = "This reset link is invalid or has expired. Request a new one.";
        var user = await users.FindByEmailAsync(request.Email.Trim()) ?? throw new DomainException(invalid);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await users.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))) throw new DomainException(invalid);
        result.ThrowIfFailed("NewPassword");
        await users.SetLockoutEndDateAsync(user, null);
        await sessions.RevokeAllAsync(user.Id, null, ct);
        await transaction.CommitAsync(ct);
    }

    public async Task VerifyEmailAsync(VerifyEmailRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(request.UserId.ToString());
        if (user is { EmailConfirmed: true }) return;
        if (user is null || !(await users.ConfirmEmailAsync(user, request.Token)).Succeeded)
            throw new DomainException("This confirmation link is invalid or has expired. Request a new one from your profile.");
    }

    public async Task ResendVerificationAsync(CancellationToken ct)
    {
        var user = (await users.FindByIdAsync(work.RequiredUserId.ToString()))!;
        if (user.EmailConfirmed) return;
        emails.VerifyEmail(user.Email!, user.FirstName, user.Id, await users.GenerateEmailConfirmationTokenAsync(user));
        await db.SaveChangesAsync(ct);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = (await users.FindByIdAsync(work.RequiredUserId.ToString()))!;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
            throw new DomainException("Your current password is incorrect.");
        result.ThrowIfFailed("NewPassword");
        await sessions.RevokeAllAsync(user.Id, work.SessionId, ct);
        await transaction.CommitAsync(ct);
    }

    public async Task UpdateProfileAsync(UpdateProfileRequest request, CancellationToken ct)
    {
        var user = (await users.FindByIdAsync(work.RequiredUserId.ToString()))!;
        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName.Trim();
        user.JobTitle = Text.Clean(request.JobTitle);
        user.PhoneNumber = Text.Clean(request.PhoneNumber);
        (await users.UpdateAsync(user)).ThrowIfFailed();
    }
}

public class AuthenticationFailedException(string message) : Exception(message);
