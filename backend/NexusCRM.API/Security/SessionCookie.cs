using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using NexusCRM.Application.Auth;

namespace NexusCRM.API.Security;

/// <summary>Issues and clears the browser cookies: the session cookie and the antiforgery token.</summary>
public class SessionCookie(IAntiforgery antiforgery)
{
    public const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
    public const string SessionIdClaim = "sid";

    /// <summary>Names Angular's HttpClient uses on its own.</summary>
    public const string CsrfCookie = "XSRF-TOKEN";
    public const string CsrfHeader = "X-XSRF-TOKEN";

    public async Task SignInAsync(HttpContext context, SessionGrant grant)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, grant.UserId.ToString()),
            new Claim(SessionIdClaim, grant.SessionId.ToString())
        ], Scheme);
        var principal = new ClaimsPrincipal(identity);
        await context.SignInAsync(Scheme, principal, new AuthenticationProperties { IsPersistent = grant.Persistent });
        context.User = principal;
        IssueCsrfToken(context);
    }

    public async Task SignOutAsync(HttpContext context)
    {
        await context.SignOutAsync(Scheme);
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
        IssueCsrfToken(context);
    }

    /// <summary>
    /// The token is tied to the signed-in user, so it is issued again whenever that changes. Scripts must be able to
    /// read it, because sending it back in a header is what proves the request came from our own pages.
    /// </summary>
    public void IssueCsrfToken(HttpContext context)
    {
        var tokens = antiforgery.GetAndStoreTokens(context);
        context.Response.Cookies.Append(CsrfCookie, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });
    }

    public static (Guid UserId, Guid SessionId)? Read(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
        && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
        && Guid.TryParse(user.FindFirstValue(SessionIdClaim), out var sessionId)
            ? (userId, sessionId)
            : null;
}
