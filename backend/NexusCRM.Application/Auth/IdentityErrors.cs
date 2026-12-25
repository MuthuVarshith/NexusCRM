using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;

namespace NexusCRM.Application.Auth;

public static class IdentityErrors
{
    /// <summary>Reports Identity's errors against the form field that caused them.</summary>
    public static void ThrowIfFailed(this IdentityResult result, string passwordField = "Password")
    {
        if (result.Succeeded) return;
        // The user name is always the email address, so its errors would only repeat the email's.
        throw new ValidationException(result.Errors
            .Where(e => !e.Code.Contains("UserName", StringComparison.Ordinal))
            .Select(e => e.Code == nameof(IdentityErrorDescriber.DuplicateEmail)
                ? new ValidationFailure("Email", "An account with this email already exists. Sign in instead.")
                : new ValidationFailure(
                    e.Code.StartsWith("Password", StringComparison.Ordinal) ? passwordField : "Email", e.Description)));
    }
}
