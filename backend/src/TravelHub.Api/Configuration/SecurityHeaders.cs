namespace TravelHub.Api.Configuration;

/// <summary>
/// Safe headers on every API response. Same values as frontend/next.config.ts (which skips /api so the proxied
/// answer carries these once). No full CSP: only frame-ancestors, so nothing the pages load can be blocked.
/// </summary>
public static class SecurityHeaders
{
    public static readonly IReadOnlyDictionary<string, string> Values = new Dictionary<string, string>
    {
        ["Content-Security-Policy"] = "frame-ancestors 'none'",
        ["X-Frame-Options"] = "DENY",
        ["X-Content-Type-Options"] = "nosniff",
        ["Referrer-Policy"] = "strict-origin-when-cross-origin",
        // Camera stays allowed for the site itself: staff scan ticket QR codes at check-in.
        ["Permissions-Policy"] = "camera=(self), microphone=(), geolocation=()",
    };

    /// <summary>Set when the response starts, so error answers written after a reset get them too.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                Apply(context.Response.Headers);
                return Task.CompletedTask;
            });
            return next(context);
        });

    public static void Apply(IHeaderDictionary headers)
    {
        foreach (var (name, value) in Values) headers[name] = value;
    }
}
