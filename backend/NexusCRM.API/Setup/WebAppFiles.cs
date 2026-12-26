namespace NexusCRM.API.Setup;

/// <summary>Serves the Angular app from <c>wwwroot</c> when an image includes it. Otherwise nginx does this.</summary>
public static class WebAppFiles
{
    // Keep in step with frontend/nexus-crm-ui/nginx/security-headers.conf.
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; "
        + "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static void UseWebAppFiles(this WebApplication app)
    {
        if (!HasWebApp(app)) return;
        app.UseStaticFiles(Options());
    }

    public static void MapWebApp(this WebApplication app)
    {
        if (!HasWebApp(app)) return;
        app.Map("/api/{**path}", () => Results.NotFound());
        app.Map("/hubs/{**path}", () => Results.NotFound());
        app.MapFallbackToFile("index.html", Options()).AllowAnonymous();
    }

    private static bool HasWebApp(WebApplication app) => app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists;

    private static StaticFileOptions Options() => new()
    {
        OnPrepareResponse = context =>
        {
            var headers = context.Context.Response.Headers;
            headers.ContentSecurityPolicy = ContentSecurityPolicy;
            // Only the names Angular generates contain a hash of the content.
            var isHashed = System.Text.RegularExpressions.Regex.IsMatch(context.File.Name, @"-[A-Za-z0-9_-]{8}\.(js|css|woff2)$");
            headers.CacheControl = isHashed ? "public, max-age=31536000, immutable" : "no-cache";
        }
    };
}
