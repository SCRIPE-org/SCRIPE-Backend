using Integrations.Domain.Entities;

namespace Integrations.Domain.Services;

/// <summary>
/// Closed server-side allowlists for persisted API key presentation metadata.
/// Only ASCII identifiers mapped client-side to Lucide icons and Nexus tokens are accepted
/// to eliminate SVG, URL, and CSS injection vectors.
/// </summary>
public static class ApiKeyMetadataAllowlist
{
    /// <summary>Permitted <c>ApiKey.UseCase</c> values.</summary>
    public static readonly IReadOnlySet<string> UseCases = new HashSet<string>(
        [
            "system_integration",
            "mobile_app",
            "analytics",
            "automation",
            "connector",
            "testing",
            "custom",
        ],
        StringComparer.Ordinal
    );

    /// <summary>Permitted <c>ApiKey.IconKey</c> Lucide icon identifiers.</summary>
    public static readonly IReadOnlySet<string> IconKeys = new HashSet<string>(
        [
            "server",
            "smartphone",
            "bar-chart-3",
            "zap",
            "plug",
            "flask-conical",
            "key-round",
            "shield",
            "globe",
            "database",
            "webhook",
            "code-2",
            "cpu",
            "layers",
        ],
        StringComparer.Ordinal
    );

    /// <summary>Permitted <c>ApiKey.IconColor</c> Nexus semantic color tokens.</summary>
    public static readonly IReadOnlySet<string> IconColors = new HashSet<string>(
        ["lime", "sky", "violet", "amber", "emerald", "rose", "slate"],
        StringComparer.Ordinal
    );

    /// <summary>Checks whether <paramref name="value"/> is omitted or in <see cref="UseCases"/>.</summary>
    public static bool IsValidUseCase(string? value) =>
        string.IsNullOrEmpty(value) || UseCases.Contains(value);

    /// <summary>Checks whether <paramref name="value"/> is omitted or in <see cref="IconKeys"/>.</summary>
    public static bool IsValidIconKey(string? value) =>
        string.IsNullOrEmpty(value) || IconKeys.Contains(value);

    /// <summary>Checks whether <paramref name="value"/> is omitted or in <see cref="IconColors"/>.</summary>
    public static bool IsValidIconColor(string? value) =>
        string.IsNullOrEmpty(value) || IconColors.Contains(value);

    /// <summary>Normalizes omitted or blank strings to <c>null</c> while preserving non-empty inputs for validation.</summary>
    public static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// Strict validator, canonicalizer, and fail-closed runtime matcher for <c>ApiKey.AllowedOrigins</c>.
/// Enforces exact <c>(scheme, host, port)</c> authority matching with zero wildcards, paths,
/// queries, fragments, userinfo, IPv6 scope IDs, or <c>null</c> origins.
/// </summary>
public static class ApiKeyAllowedOrigins
{
    public const int MaxEntries = 50;
    public const int MaxStoredLength = 2000;

    public const string InvalidMessage =
        "Enter up to 50 absolute origins (https:// required for Production and Staging; http://localhost or http://127.0.0.1 permitted only for Development) without wildcards, paths, queries, fragments, or userinfo.";

    /// <summary>
    /// Validates and canonicalizes a comma- or newline-delimited origin list for persistence.
    /// Null or whitespace yields <paramref name="canonical"/> = <c>null</c> (server-to-server key).
    /// </summary>
    public static bool TryNormalize(
        string? raw,
        ApiKeyEnvironment environment,
        out string? canonical,
        out string? error
    )
    {
        canonical = null;
        error = null;

        if (string.IsNullOrWhiteSpace(raw))
            return true;

        var normalizedDelimiters = raw.Replace("\r\n", ",", StringComparison.Ordinal)
            .Replace('\n', ',')
            .Replace('\r', ',');
        var parts = normalizedDelimiters.Split(',', StringSplitOptions.TrimEntries);

        if (parts.Length > MaxEntries)
        {
            error = InvalidMessage;
            return false;
        }

        var unique = new List<string>(parts.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var part in parts)
        {
            if (string.IsNullOrEmpty(part))
            {
                error = InvalidMessage;
                return false;
            }

            if (
                !TryCanonicalizeOrigin(
                    part,
                    allowLocalhostHttp: environment == ApiKeyEnvironment.Development,
                    out var entry
                )
            )
            {
                error = InvalidMessage;
                return false;
            }

            if (seen.Add(entry))
                unique.Add(entry);
        }

        var joined = string.Join(",", unique);
        if (joined.Length > MaxStoredLength)
        {
            error = InvalidMessage;
            return false;
        }

        canonical = joined;
        return true;
    }

    /// <summary>
    /// Evaluates whether the request's <c>Origin</c> header collection satisfies the key's
    /// persisted <paramref name="storedAllowedOrigins"/>. A single canonical matching header
    /// is required when restricted; empty <paramref name="storedAllowedOrigins"/> allows
    /// server-to-server calls without origin checks.
    /// </summary>
    public static bool AllowsRequestOrigins(
        string? storedAllowedOrigins,
        IReadOnlyList<string?> originHeaders,
        ApiKeyEnvironment environment
    )
    {
        if (string.IsNullOrWhiteSpace(storedAllowedOrigins))
            return true;

        if (originHeaders.Count != 1)
            return false;

        var allowLocalhostHttp = environment == ApiKeyEnvironment.Development;
        if (
            !TryCanonicalizeOrigin(
                originHeaders[0],
                allowLocalhostHttp,
                out var requestOrigin
            )
        )
        {
            return false;
        }

        // Re-validate every stored entry so a corrupted DB row fails closed.
        var entries = storedAllowedOrigins.Split(',', StringSplitOptions.TrimEntries);
        if (entries.Length == 0)
            return false;

        var matched = false;
        foreach (var stored in entries)
        {
            if (
                !TryCanonicalizeOrigin(stored, allowLocalhostHttp, out var canonicalStored)
            )
            {
                return false;
            }

            if (string.Equals(canonicalStored, requestOrigin, StringComparison.OrdinalIgnoreCase))
                matched = true;
        }

        return matched;
    }

    /// <summary>Parses a single strict RFC 6454 origin without path, query, fragment, userinfo, or wildcard.</summary>
    public static bool TryCanonicalizeOrigin(
        string? raw,
        bool allowLocalhostHttp,
        out string canonical
    )
    {
        canonical = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var trimmed = raw.Trim();
        if (
            string.Equals(trimmed, "null", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains('*', StringComparison.Ordinal)
            || trimmed.Contains('%', StringComparison.Ordinal)
            || trimmed.Contains('?', StringComparison.Ordinal)
            || trimmed.Contains('#', StringComparison.Ordinal)
            || trimmed.Contains('@', StringComparison.Ordinal)
        )
        {
            return false;
        }

        var schemeSep = trimmed.IndexOf("://", StringComparison.Ordinal);
        if (schemeSep <= 0)
            return false;

        // Reject any path component (including trailing slash) beyond scheme://authority.
        if (trimmed.IndexOf('/', schemeSep + 3) >= 0)
            return false;

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return false;

        if (
            !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || uri.AbsolutePath != "/"
            || string.IsNullOrWhiteSpace(uri.Host)
        )
        {
            return false;
        }

        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme == "https")
        {
            // Permitted for all environments.
        }
        else if (scheme == "http")
        {
            if (!allowLocalhostHttp)
                return false;

            var host = uri.Host.ToLowerInvariant();
            if (host != "localhost" && host != "127.0.0.1")
                return false;
        }
        else
        {
            return false;
        }

        // Reject non-canonical explicit default ports? GetLeftPart normalizes default ports safely.
        canonical = uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
        return !string.IsNullOrEmpty(canonical);
    }
}
