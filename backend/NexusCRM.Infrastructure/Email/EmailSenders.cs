using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using NexusCRM.Application.Common;

namespace NexusCRM.Infrastructure.Email;

public class EmailOptions
{
    /// <summary>SMTP server. When empty, emails are written to the log instead of being sent.</summary>
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool UseTls { get; set; } = true;
    public string From { get; set; } = "NexusCRM <no-reply@localhost>";
}

public class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        var settings = options.Value;
        var message = new MimeMessage { Subject = subject, Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody() };
        message.From.Add(MailboxAddress.Parse(settings.From));
        message.To.Add(MailboxAddress.Parse(to));

        using var client = new SmtpClient { Timeout = 15_000 };
        // With TLS on, a server that cannot encrypt is an error, not a reason to send in the clear.
        var security = !settings.UseTls ? SecureSocketOptions.None
            : settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(settings.Host!, settings.Port, security, ct);
        if (!string.IsNullOrEmpty(settings.Username))
            await client.AuthenticateAsync(settings.Username, settings.Password ?? "", ct);
        await client.SendAsync(new MailKit.SendRequest(message), ct);
        await client.DisconnectAsync(true, ct);
    }
}

/// <summary>Development stand-in for a mail server: delivers nothing and logs the message. Refused in production.</summary>
public class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        logger.LogInformation("Email not sent (no SMTP server configured). To: {To}. Subject: {Subject}. Body: {Body}", to, subject, htmlBody);
        return Task.CompletedTask;
    }
}

/// <summary>For the hosted demo without a mail server. The body is not logged, because it can contain sign-in links.</summary>
public class DiscardingEmailSender(ILogger<DiscardingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        logger.LogInformation("Email discarded (no SMTP server configured). Subject: {Subject}", subject);
        return Task.CompletedTask;
    }
}
