namespace API.Security;

/// <summary>
/// Hardened, unit-testable CORS origin matcher for the Production policy.
///
/// Rules:
///  • HTTPS only (production never allows http origins).
///  • No embedded credentials (userinfo) in the origin.
///  • Exact entries match the full origin (scheme+host+port), case-insensitive.
///  • Wildcard entries ("https://*.admin.scripe.org") match ONLY strict subdomains on a
///    label boundary — never the apex, never lookalikes:
///        ✓ https://x.admin.scripe.org, https://a.b.admin.scripe.org
///        ✗ https://admin.scripe.org.evil.com   (different registrable domain)
///        ✗ https://evil-admin.scripe.org        (no label boundary)
///        ✗ https://admin.scripe.org             (apex, matched only by an exact entry)
///  • Non-default ports on wildcard matches are rejected.
/// </summary>
public static class CorsOriginValidator
{
    public static bool IsAllowed(string? origin, IReadOnlyCollection<string>? allowedOrigins)
    {
        if (
            string.IsNullOrWhiteSpace(origin)
            || allowedOrigins is null
            || allowedOrigins.Count == 0
        )
            return false;

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
            return false;

        // Production CORS is https-only and must never carry credentials in the origin.
        if (
            !string.Equals(originUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        )
            return false;
        if (!string.IsNullOrEmpty(originUri.UserInfo))
            return false;

        var normalizedOrigin = originUri.GetLeftPart(UriPartial.Authority);

        foreach (var allowed in allowedOrigins)
        {
            if (string.IsNullOrWhiteSpace(allowed))
                continue;

            if (allowed.Contains('*', StringComparison.Ordinal))
            {
                if (MatchesWildcard(originUri, allowed))
                    return true;
            }
            else
            {
                var trimmed = allowed.TrimEnd('/');
                if (
                    string.Equals(normalizedOrigin, trimmed, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                        origin.TrimEnd('/'),
                        trimmed,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool MatchesWildcard(Uri originUri, string pattern)
    {
        var sep = pattern.IndexOf("://", StringComparison.Ordinal);
        if (sep < 0)
            return false;

        var scheme = pattern[..sep];
        var hostPattern = pattern[(sep + 3)..].TrimEnd('/'); // e.g. "*.admin.scripe.org"

        if (!string.Equals(originUri.Scheme, scheme, StringComparison.OrdinalIgnoreCase))
            return false;

        // Only support a single leading "*." wildcard label.
        if (!hostPattern.StartsWith("*.", StringComparison.Ordinal))
            return false;

        var baseHost = hostPattern[2..]; // "admin.scripe.org"
        if (string.IsNullOrEmpty(baseHost))
            return false;

        var host = originUri.Host;

        // Strict subdomain on a label boundary: host endsWith ".{baseHost}" with a non-empty label.
        return originUri.IsDefaultPort
            && host.EndsWith("." + baseHost, StringComparison.OrdinalIgnoreCase)
            && host.Length > baseHost.Length + 1;
    }
}
