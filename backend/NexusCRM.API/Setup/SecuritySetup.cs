using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using NexusCRM.API.Security;
using NexusCRM.Application.Auth;

namespace NexusCRM.API.Setup;

public static class SecuritySetup
{
    public const string AuthRateLimit = "auth";

    public static IServiceCollection AddApiSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SecurityOptions>(configuration.GetSection("Security"));
        var security = configuration.GetSection("Security").Get<SecurityOptions>() ?? new SecurityOptions();
        var securePolicy = security.RequireSecureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        // The __Host- prefix makes browsers insist on Secure, no Domain and Path=/, so a subdomain cannot plant a cookie.
        var prefix = security.RequireSecureCookies ? "__Host-" : "";

        services.AddAuthentication(SessionCookie.Scheme).AddCookie(options =>
        {
            options.Cookie.Name = prefix + "nexus-session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = securePolicy;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = SessionService.PersistentLifetime;
            options.SlidingExpiration = true;
            // This is an API: answer with a status code, not a redirect to a login page.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = prefix + "nexus-csrf";
            options.Cookie.SecurePolicy = securePolicy;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.HeaderName = SessionCookie.CsrfHeader;
        });
        services.AddScoped<SessionCookie>();

        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        // Endpoints are closed unless they say [AllowAnonymous].
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(security.AllowedOrigins).AllowCredentials()
            .WithMethods("GET", "POST", "PUT", "DELETE").WithHeaders("Content-Type", SessionCookie.CsrfHeader, "X-Requested-With", "X-SignalR-User-Agent")));

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            if (!string.IsNullOrWhiteSpace(security.ClientAddressHeader)) options.ForwardedForHeaderName = security.ClientAddressHeader;
            // The proxy's address is not known in advance inside a container network.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                "auth:" + context.Connection.RemoteIpAddress, _ => PerMinute(security.AuthRequestsPerMinute)));
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.Request.Path.StartsWithSegments("/health")
                    ? RateLimitPartition.GetNoLimiter("health")
                    : RateLimitPartition.GetFixedWindowLimiter(
                        SessionCookie.Read(context.User)?.UserId.ToString() ?? "ip:" + context.Connection.RemoteIpAddress,
                        _ => PerMinute(security.RequestsPerMinute)));
        });
        return services;

        static FixedWindowRateLimiterOptions PerMinute(int permits) => new() { PermitLimit = permits, Window = TimeSpan.FromMinutes(1) };
    }

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            // Answers contain private data and must not be kept by the browser or a proxy.
            headers.CacheControl = "no-store";
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        }
        await next();
    });
}
