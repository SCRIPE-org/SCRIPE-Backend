using Core.Application.Abstractions;
using Identity.Application.Options;
using Microsoft.Extensions.Options;

namespace API.Security;

/// <summary>
/// Hardened, unit-testable CORS origin matcher for the Production policy.
///
/// Rules:
///  • HTTPS only (production never allows http origins).
///  • No embedded credentials (userinfo) in the origin.
///  • Exact entries match the full origin (scheme+host+port), case-insensitive.
///  • Wildcard entries ("https://*.admin.scripe.org") match ONLY a single subdomain label on a
///    label boundary — never multi-level subdomains, never the apex, never lookalikes:
///        ✓ https://x.admin.scripe.org
///        ✗ https://a.b.admin.scripe.org         (multi-level subdomain rejected)
///        ✗ https://admin.scripe.org.evil.com   (different registrable domain)
///        ✗ https://evil-admin.scripe.org        (no label boundary)
///        ✗ https://admin.scripe.org             (apex, matched only by an exact entry)
///  • Non-default ports on wildcard matches are rejected.
/// </summary>
public static class CorsOriginValidator
{
    /// <summary>
    /// Evaluates <paramref name="origin"/> against the static allowlist first and falls back to
    /// dynamic verified custom tenant domains when <c>EnableDynamicVerifiedDomainCorsAndCsrf</c>
    /// is enabled (<c>GAP-02</c>).
    /// </summary>
    public static async Task<bool> IsOriginOrVerifiedDomainAllowedAsync(
        string? origin,
        IReadOnlyCollection<string>? allowedOrigins,
        bool allowDevelopmentLocalhost,
        IServiceProvider? requestServices,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(origin))
            return false;

        var staticAllowed = allowDevelopmentLocalhost
            ? IsDevelopmentOriginAllowed(origin, allowedOrigins)
            : IsAllowed(origin, allowedOrigins);
        if (staticAllowed)
            return true;

        var federation = requestServices?.GetService<IOptions<CentralFederationOptions>>()?.Value;
        if (federation is not { Enabled: true, EnableDynamicVerifiedDomainCorsAndCsrf: true })
            return false;

        var evaluator = requestServices?.GetService<IVerifiedOriginEvaluator>();
        return evaluator is not null && await evaluator.IsVerifiedOriginAsync(origin, ct);
    }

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

    /// <summary>
    /// Development-only origin matcher: permits the explicitly configured origins plus the local
    /// multi-tenant development hosts (<c>localhost:3000/3001</c> and <c>*.localhost:3000</c> over
    /// http/https) with the same strict label-boundary and no-userinfo guarantees as Production.
    /// </summary>
    public static bool IsDevelopmentOriginAllowed(
        string? origin,
        IReadOnlyCollection<string>? configuredOrigins
    )
    {
        if (string.IsNullOrWhiteSpace(origin))
            return false;

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
            return false;

        if (originUri.Scheme != Uri.UriSchemeHttp && originUri.Scheme != Uri.UriSchemeHttps)
            return false;
        if (!string.IsNullOrEmpty(originUri.UserInfo))
            return false;

        if (MatchesLocalhostTenantDev(originUri))
            return true;

        return configuredOrigins is { Count: > 0 }
            && MatchesAnyEntry(origin, originUri, configuredOrigins, allowHttp: true);
    }

    /// <summary>
    /// Matches <paramref name="origin"/> against <paramref name="allowedOrigins"/> (exact or <c>*.host[:port]</c>)
    /// with strict label boundaries and no embedded credentials. Used by CSRF Layer 1 as well as CORS.
    /// </summary>
    public static bool MatchesAnyEntry(
        string? origin,
        Uri originUri,
        IReadOnlyCollection<string> allowedOrigins,
        bool allowHttp
    )
    {
        if (string.IsNullOrWhiteSpace(origin) || !string.IsNullOrEmpty(originUri.UserInfo))
            return false;
        if (
            !allowHttp
            && !string.Equals(
                originUri.Scheme,
                Uri.UriSchemeHttps,
                StringComparison.OrdinalIgnoreCase
            )
        )
            return false;

        var normalizedOrigin = originUri.GetLeftPart(UriPartial.Authority);

        foreach (var allowed in allowedOrigins)
        {
            if (string.IsNullOrWhiteSpace(allowed))
                continue;

            if (allowed.Contains('*', StringComparison.Ordinal))
            {
                if (MatchesWildcard(originUri, allowed, allowExplicitPort: allowHttp))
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

    private static bool MatchesLocalhostTenantDev(Uri originUri)
    {
        var host = originUri.Host;
        var port = originUri.Port;

        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
            return port is 3000 or 3001;

        return port == 3000
            && host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            && host.Length > ".localhost".Length;
    }

    private static bool MatchesWildcard(
        Uri originUri,
        string pattern,
        bool allowExplicitPort = false
    )
    {
        var sep = pattern.IndexOf("://", StringComparison.Ordinal);
        if (sep < 0)
            return false;

        var scheme = pattern[..sep];
        var authorityPattern = pattern[(sep + 3)..].TrimEnd('/'); // e.g. "*.admin.scripe.org" or "*.localhost:3000"

        if (!string.Equals(originUri.Scheme, scheme, StringComparison.OrdinalIgnoreCase))
            return false;

        int? requiredPort = null;
        var hostPattern = authorityPattern;
        var colon = authorityPattern.IndexOf(':', StringComparison.Ordinal);
        if (colon >= 0)
        {
            if (
                !allowExplicitPort
                || !int.TryParse(authorityPattern[(colon + 1)..], out var parsedPort)
            )
                return false;
            requiredPort = parsedPort;
            hostPattern = authorityPattern[..colon];
        }

        // Only support a single leading "*." wildcard label.
        if (!hostPattern.StartsWith("*.", StringComparison.Ordinal))
            return false;

        var baseHost = hostPattern[2..]; // "admin.scripe.org"
        if (string.IsNullOrEmpty(baseHost))
            return false;

        var portOk = requiredPort.HasValue
            ? originUri.Port == requiredPort.Value
            : originUri.IsDefaultPort;
        var host = originUri.Host;
        var suffix = "." + baseHost;

        // Single-label subdomain on a label boundary: host is "<label>.<baseHost>" with non-empty label containing no '.'.
        if (
            !portOk
            || !host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            || host.Length <= suffix.Length
        )
        {
            return false;
        }

        var subdomainLabel = host.AsSpan(0, host.Length - suffix.Length);
        return !subdomainLabel.IsEmpty && !subdomainLabel.Contains('.');
    }
}
