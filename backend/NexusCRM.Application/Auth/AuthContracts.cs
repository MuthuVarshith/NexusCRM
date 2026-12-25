using FluentValidation;
using NexusCRM.Application.Common;
using NexusCRM.Domain.Identity;

namespace NexusCRM.Application.Auth;

/// <summary>What the API needs to issue the session cookie.</summary>
public record SessionGrant(Guid UserId, Guid SessionId, bool Persistent);

public record RegisterRequest(
    string FirstName, string LastName, string Email, string Password, string OrganizationName, string? TimeZone);

public record LoginRequest(string Email, string Password, bool RememberMe);

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string Email, string Token, string NewPassword);

public record VerifyEmailRequest(Guid UserId, string Token);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public record UpdateProfileRequest(string FirstName, string LastName, string? JobTitle, string? PhoneNumber);

public record AcceptInvitationRequest(string Token, string? FirstName, string? LastName, string? Password);

public record SwitchOrganizationRequest(Guid OrganizationId);

public record InvitationPreview(string OrganizationName, string Email, TenantRole Role, string InvitedBy, bool HasAccount);

public record OrganizationSummary(Guid Id, string Name, TenantRole Role);

public record CurrentUserDto(
    Guid Id, string Email, bool EmailConfirmed, string FirstName, string LastName, string? JobTitle, string? PhoneNumber,
    OrganizationSummary? Organization, string? Currency, string? TimeZone,
    IReadOnlyList<Permission> Permissions, IReadOnlyList<OrganizationSummary> Organizations);

public record SessionDto(
    Guid Id, string? IpAddress, string? UserAgent, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, bool IsCurrent);

public class RegisterValidator : AbstractValidator<RegisterRequest>
{
    public RegisterValidator()
    {
        RuleFor(x => x.FirstName).RequiredText(100);
        RuleFor(x => x.LastName).RequiredText(100);
        RuleFor(x => x.Email).NotEmpty();
        RuleFor(x => (string?)x.Email).OptionalEmail().OverridePropertyName("Email");
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
        RuleFor(x => x.OrganizationName).RequiredText(120);
        RuleFor(x => x.TimeZone).Must(BeTimeZone).WithMessage("Choose a valid time zone.");
    }

    internal static bool BeTimeZone(string? id) => id is null || TimeZoneInfo.TryFindSystemTimeZoneById(id, out _);
}

public class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).RequiredText(254);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public class ForgotPasswordValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordValidator() => RuleFor(x => x.Email).RequiredText(254);
}

public class ResetPasswordValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.Email).RequiredText(254);
        RuleFor(x => x.Token).RequiredText(2000);
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128);
    }
}

public class VerifyEmailValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).RequiredText(2000);
    }
}

public class ChangePasswordValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128);
    }
}

public class UpdateProfileValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileValidator()
    {
        RuleFor(x => x.FirstName).RequiredText(100);
        RuleFor(x => x.LastName).RequiredText(100);
        RuleFor(x => x.JobTitle).OptionalText(150);
        RuleFor(x => x.PhoneNumber).OptionalPhone();
    }
}

public class AcceptInvitationValidator : AbstractValidator<AcceptInvitationRequest>
{
    public AcceptInvitationValidator()
    {
        RuleFor(x => x.Token).RequiredText(200);
        RuleFor(x => x.FirstName).OptionalText(100);
        RuleFor(x => x.LastName).OptionalText(100);
        RuleFor(x => x.Password).MaximumLength(128);
    }
}

public class SwitchOrganizationValidator : AbstractValidator<SwitchOrganizationRequest>
{
    public SwitchOrganizationValidator() => RuleFor(x => x.OrganizationId).NotEmpty();
}
