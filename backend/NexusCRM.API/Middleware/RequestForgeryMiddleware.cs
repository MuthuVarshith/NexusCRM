using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NexusCRM.API.Setup;
using NexusCRM.Application.Common;

namespace NexusCRM.API.Middleware;

/// <summary>
/// Protects cookie-authenticated requests against other sites. API writes need the antiforgery token. WebSockets
/// cannot send headers, so the hub checks the browser's Origin header instead.
/// </summary>
public class RequestForgeryMiddleware(RequestDelegate next, IOptions<SecurityOptions> security, IOptions<AppOptions> app)
{
    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery, IProblemDetailsService problems)
    {
        var path = context.Request.Path;
        var isSafe = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)
            || HttpMethods.IsOptions(context.Request.Method);

        var allowed = path.StartsWithSegments("/hubs")
            ? IsOwnOrigin(context)
            : isSafe || !path.StartsWithSegments("/api") || await antiforgery.IsRequestValidAsync(context);
        if (allowed)
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Your session changed. Reload the page and try again.",
                Extensions = { ["code"] = "antiforgery" }
            }
        });
    }

    private bool IsOwnOrigin(HttpContext context)
    {
        var origin = context.Request.Headers.Origin.ToString();
        // Browsers always send Origin on WebSocket requests; other clients do not carry a victim's cookies.
        if (origin.Length == 0) return true;
        return string.Equals(origin, $"{context.Request.Scheme}://{context.Request.Host}", StringComparison.OrdinalIgnoreCase)
            || string.Equals(origin, app.Value.PublicUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
            || security.Value.AllowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase);
    }
}
