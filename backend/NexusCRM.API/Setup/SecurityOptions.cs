namespace NexusCRM.API.Setup;

public class SecurityOptions
{
    /// <summary>
    /// Marks cookies Secure on every response. Turn off only to serve plain http on localhost. Defaults to on.
    /// </summary>
    public bool RequireSecureCookies { get; set; } = true;

    /// <summary>Other origins that may call the API from a browser. Empty when the UI is served from the same site.</summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>Set when the API is only reachable through a reverse proxy that sets X-Forwarded-* itself.</summary>
    public bool TrustForwardedHeaders { get; set; }

    /// <summary>Sign-in, registration and password reset attempts per client address and minute.</summary>
    public int AuthRequestsPerMinute { get; set; } = 20;

    /// <summary>All other requests per user, or per address when signed out, and minute.</summary>
    public int RequestsPerMinute { get; set; } = 600;
}
