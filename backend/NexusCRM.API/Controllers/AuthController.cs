using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NexusCRM.API.Security;
using NexusCRM.API.Setup;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Common;
using NexusCRM.Application.Organizations;

namespace NexusCRM.API.Controllers;

public record SessionStateDto(CurrentUserDto? User);

public class AuthController(AuthService auth, SessionService sessions, InvitationService invitations, SessionCookie cookie)
    : ApiController
{
    /// <summary>Who is signed in, or null. Also issues the antiforgery token, so clients call it first.</summary>
    [HttpGet("session"), AllowAnonymous]
    public async Task<SessionStateDto> GetSession([FromServices] WorkContext work, CancellationToken ct)
    {
        cookie.IssueCsrfToken(HttpContext);
        return new SessionStateDto(work.UserId is null ? null : await auth.GetCurrentUserAsync(ct));
    }

    /// <summary>Creates an account together with its first organization, and signs in.</summary>
    [HttpPost("register"), AllowAnonymous, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        await cookie.SignInAsync(HttpContext, await auth.RegisterAsync(request, ct));
        return NoContent();
    }

    [HttpPost("login"), AllowAnonymous, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        await cookie.SignInAsync(HttpContext, await auth.LoginAsync(request, ct));
        return NoContent();
    }

    [HttpPost("logout"), Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(ct);
        await cookie.SignOutAsync(HttpContext);
        return NoContent();
    }

    /// <summary>Always answers 202, whether or not the address has an account.</summary>
    [HttpPost("forgot-password"), AllowAnonymous, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await auth.ForgotPasswordAsync(request.Email, ct);
        return Accepted();
    }

    [HttpPost("reset-password"), AllowAnonymous, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    [HttpPost("verify-email"), AllowAnonymous, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request, CancellationToken ct)
    {
        await auth.VerifyEmailAsync(request, ct);
        return NoContent();
    }

    [HttpPost("resend-verification"), Authorize, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ResendVerification(CancellationToken ct)
    {
        await auth.ResendVerificationAsync(ct);
        return Accepted();
    }

    [HttpPut("profile"), Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request, CancellationToken ct)
    {
        await auth.UpdateProfileAsync(request, ct);
        return NoContent();
    }

    /// <summary>Changes the password and signs out every other browser.</summary>
    [HttpPut("password"), Authorize, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(request, ct);
        return NoContent();
    }

    [HttpGet("sessions"), Authorize]
    public Task<IReadOnlyList<SessionDto>> ListSessions(CancellationToken ct) => sessions.ListAsync(ct);

    [HttpDelete("sessions/{id:guid}"), Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSession(Guid id, CancellationToken ct)
    {
        await sessions.RevokeAsync(id, ct);
        return NoContent();
    }

    /// <summary>Makes another organization the active one. The caller must be an active member of it.</summary>
    [HttpPost("switch-organization"), Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SwitchOrganization(SwitchOrganizationRequest request, CancellationToken ct)
    {
        await sessions.SwitchOrganizationAsync(request.OrganizationId, ct);
        return NoContent();
    }

    [HttpGet("invitations/{token}"), AllowAnonymous, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    public Task<InvitationPreview> PreviewInvitation(string token, CancellationToken ct) => invitations.PreviewAsync(token, ct);

    [HttpPost("invitations/accept"), AllowAnonymous, EnableRateLimiting(SecuritySetup.AuthRateLimit)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AcceptInvitation(AcceptInvitationRequest request, CancellationToken ct)
    {
        if (await invitations.AcceptAsync(request, ct) is { } grant) await cookie.SignInAsync(HttpContext, grant);
        return NoContent();
    }
}
