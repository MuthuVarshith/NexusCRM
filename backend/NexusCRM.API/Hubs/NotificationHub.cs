using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using NexusCRM.API.Security;
using NexusCRM.Application.Common;
using NexusCRM.Application.Notifications;
using NexusCRM.Domain.Automation;

namespace NexusCRM.API.Hubs;

public interface INotificationClient
{
    Task NotificationReceived(NotificationDto notification);
}

/// <summary>
/// Server to browser only. A connection joins a group named after its own session, taken from the authenticated
/// cookie; clients cannot choose what to listen to.
/// </summary>
[Authorize]
public class NotificationHub : Hub<INotificationClient>
{
    public const string Path = "/hubs/notifications";

    public static string Group(Guid sessionId) => $"session:{sessionId}";

    public override async Task OnConnectedAsync()
    {
        if (SessionCookie.Read(Context.User!) is not { } session)
        {
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, Group(session.SessionId));
    }
}

/// <summary>
/// Looks up, for every notification, which of the recipient's sessions are currently valid and working in the
/// notification's organization. A browser that switched organization or was signed out receives nothing, even if
/// its connection is still open.
/// </summary>
public class SignalRNotificationPusher(
    IHubContext<NotificationHub, INotificationClient> hub, IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<SignalRNotificationPusher> logger) : INotificationPusher
{
    public async Task PushAsync(IReadOnlyCollection<Notification> notifications, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var now = clock.GetUtcNow();
            foreach (var recipient in notifications.GroupBy(n => (n.TenantId, n.UserId)))
            {
                var (tenantId, userId) = recipient.Key;
                var sessions = await db.Sessions
                    .Where(s => s.UserId == userId && s.ActiveTenantId == tenantId && s.RevokedAt == null && s.ExpiresAt > now)
                    .Select(s => s.Id).ToListAsync(ct);
                if (sessions.Count == 0) continue;

                var browsers = hub.Clients.Groups(sessions.Select(NotificationHub.Group));
                foreach (var notification in recipient) await browsers.NotificationReceived(NotificationDto.From(notification));
            }
        }
        catch (Exception exception)
        {
            // The notification is already saved and shows up on the next load, so the user's request must not fail.
            logger.LogWarning(exception, "Notifications could not be pushed");
        }
    }
}
