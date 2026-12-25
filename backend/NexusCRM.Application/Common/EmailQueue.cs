using System.Net;
using Microsoft.Extensions.Options;
using NexusCRM.Domain.Automation;

namespace NexusCRM.Application.Common;

public class AppOptions
{
    /// <summary>Address people use to open NexusCRM. Links in emails start with it.</summary>
    public string PublicUrl { get; set; } = "http://localhost:4200";
}

/// <summary>Queues emails in the current unit of work. A background job delivers them, with retries.</summary>
public class EmailQueue(IAppDbContext db, IOptions<AppOptions> options, TimeProvider clock)
{
    public void VerifyEmail(string to, string firstName, Guid userId, string token) => Enqueue(to,
        "Confirm your email address", $"Hi {firstName}, confirm this address to start inviting teammates.",
        "Confirm email address", $"/verify-email?user={userId}&token={Uri.EscapeDataString(token)}");

    public void ResetPassword(string to, string firstName, string token) => Enqueue(to,
        "Reset your NexusCRM password",
        $"Hi {firstName}, use this link within the next two hours to choose a new password. If you did not ask for it, ignore this email.",
        "Choose a new password", $"/reset-password?email={Uri.EscapeDataString(to)}&token={Uri.EscapeDataString(token)}");

    public void Invite(string to, string organization, string invitedBy, string token) => Enqueue(to,
        $"Join {organization} on NexusCRM", $"{invitedBy} invited you to join {organization}. The invitation is valid for 7 days.",
        "Accept invitation", $"/accept-invitation?token={Uri.EscapeDataString(token)}");

    private void Enqueue(string to, string subject, string message, string button, string path)
    {
        var now = clock.GetUtcNow();
        var url = WebUtility.HtmlEncode(options.Value.PublicUrl.TrimEnd('/') + path);
        db.EmailMessages.Add(new EmailMessage
        {
            To = to,
            Subject = subject,
            HtmlBody = $"""
                <div style="font-family:Arial,sans-serif;max-width:520px;color:#16243a;line-height:1.5">
                  <p>{WebUtility.HtmlEncode(message)}</p>
                  <p><a href="{url}" style="background:#0b5c66;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none">{button}</a></p>
                  <p style="font-size:12px;color:#5b6778">If the button does not work, open {url}</p>
                </div>
                """,
            CreatedAt = now,
            NextAttemptAt = now
        });
    }
}
