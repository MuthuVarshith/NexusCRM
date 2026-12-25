using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using NexusCRM.API.Security;
using NexusCRM.Application.Auth;
using NexusCRM.Application.Common;

namespace NexusCRM.API.Middleware;

/// <summary>Turns the session cookie into a user, organization and permissions, checked against the database.</summary>
public class SessionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, WorkContext work, SessionService sessions, Serilog.IDiagnosticContext log)
    {
        work.CorrelationId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        context.Response.Headers["X-Correlation-Id"] = work.CorrelationId;

        if (SessionCookie.Read(context.User) is { } session)
        {
            if (await sessions.ResolveAsync(session.UserId, session.SessionId, context.RequestAborted))
            {
                log.Set("UserId", work.UserId);
                log.Set("TenantId", work.TenantId);
            }
            else
            {
                await context.SignOutAsync(SessionCookie.Scheme);
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            }
        }
        await next(context);
    }
}
