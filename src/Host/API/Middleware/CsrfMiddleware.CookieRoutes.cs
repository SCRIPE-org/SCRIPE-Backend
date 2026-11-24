namespace API.Middleware;

/// <summary>
/// Origin trust, infrastructure probe skip, and cookie-consuming route classification helpers
/// for <see cref="CsrfMiddleware"/>.
/// </summary>
public sealed partial class CsrfMiddleware
{
    private const string GuestSessionCookieName = "scr_guest_session";

    private static bool ShouldSkipCsrfTokenIssuance(string path) =>
        StartsWithPathSegment(path, "/health")
        || StartsWithPathSegment(path, "/metrics")
        || StartsWithPathSegment(path, "/.well-known");

    private static bool StartsWithPathSegment(string path, string segmentPrefix) =>
        path.StartsWith(segmentPrefix, StringComparison.OrdinalIgnoreCase)
        && (path.Length == segmentPrefix.Length || path[segmentPrefix.Length] == '/');

    private Task<bool> IsOriginTrustedAsync(HttpContext context, string origin) =>
        API.Security.CorsOriginValidator.IsOriginOrVerifiedDomainAllowedAsync(
            origin,
            _options.TrustedOrigins,
            _options.AllowDevelopmentLocalhostOrigins,
            context.RequestServices,
            context.RequestAborted
        );

    private static bool IsSameRequestAuthority(HttpContext context, string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin) || !context.Request.Host.HasValue)
            return false;

        var requestOrigin = $"{context.Request.Scheme}://{context.Request.Host.Value}";
        return string.Equals(
            origin.TrimEnd('/'),
            requestOrigin.TrimEnd('/'),
            StringComparison.OrdinalIgnoreCase
        );
    }

    private static bool IsCookieConsumingRequest(HttpContext context, string path)
    {
        if (
            context.Items.TryGetValue(
                CookieAuthMiddleware.CookieConsumedContextKey,
                out var consumed
            )
            && consumed is true
        )
        {
            return true;
        }

        if (context.Request.Cookies.Count == 0)
            return false;

        var normalizedPath = path.Length > 1 ? path.TrimEnd('/') : path;

        var isGuestCookieMutation =
            normalizedPath.Contains("/venue/guest/", StringComparison.OrdinalIgnoreCase)
            && !normalizedPath.EndsWith("/venue/guest/session", StringComparison.OrdinalIgnoreCase);
        if (
            isGuestCookieMutation
            && !string.IsNullOrEmpty(context.Request.Cookies[GuestSessionCookieName])
        )
        {
            return true;
        }

        var isCookieEndpoint =
            normalizedPath.EndsWith("/refresh", StringComparison.OrdinalIgnoreCase)
            || normalizedPath.EndsWith("/logout", StringComparison.OrdinalIgnoreCase)
            || normalizedPath.EndsWith("/stop-impersonation", StringComparison.OrdinalIgnoreCase);
        if (!isCookieEndpoint)
            return false;

        foreach (var cookie in context.Request.Cookies)
        {
            if (
                (
                    cookie.Key.EndsWith("_refresh_token", StringComparison.OrdinalIgnoreCase)
                    || cookie.Key.EndsWith(".oidc.session", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                        cookie.Key,
                        GuestSessionCookieName,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                && !string.IsNullOrEmpty(cookie.Value)
            )
            {
                return true;
            }
        }

        return false;
    }
}
