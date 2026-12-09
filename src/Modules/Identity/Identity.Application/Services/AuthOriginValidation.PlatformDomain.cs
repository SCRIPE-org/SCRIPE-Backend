using Core.Application.Settings;

namespace Identity.Application.Services;

/// <summary>
/// Platform domain suffix extraction and central origin classification helpers for <see cref="AuthOriginValidation"/>.
/// </summary>
public static partial class AuthOriginValidation
{
    /// <summary>
    /// Extracts the canonical root domain (for example <c>scripe.org</c>) from a configured
    /// <see cref="TenancySettings.PlatformDomain"/> value (<c>admin.scripe.org</c> or <c>scripe.org</c>),
    /// returning <see langword="null"/> if invalid.
    /// </summary>
    public static string? ResolvePlatformRootDomain(string? platformDomain)
    {
        if (string.IsNullOrWhiteSpace(platformDomain))
            return null;

        var normalized = platformDomain.Trim().ToLowerInvariant();
        if (
            normalized.IndexOfAny(['@', '/', '?', '#', '\\', '*', ':']) >= 0
            || normalized.Any(char.IsWhiteSpace)
            || normalized.Any(char.IsControl)
        )
        {
            return null;
        }

        if (normalized.StartsWith("admin.", StringComparison.Ordinal))
        {
            var remainder = normalized["admin.".Length..];
            if (!remainder.Contains('.', StringComparison.Ordinal))
                return null;
            normalized = remainder;
        }

        if (!normalized.Contains('.', StringComparison.Ordinal) || !IsValidDnsName(normalized))
            return null;

        return normalized;
    }

    /// <summary>
    /// Attempts to extract the single-label tenant code from a <c>{tenantCode}.admin.{rootDomain}</c>
    /// host strictly matching <paramref name="platformDomain"/>, rejecting lookalike suffixes and
    /// multi-level subdomains.
    /// </summary>
    public static bool TryExtractWorkspaceSubdomainTenant(
        string? normalizedHost,
        string? platformDomain,
        out string tenantCode
    )
    {
        tenantCode = string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedHost))
            return false;

        var host = normalizedHost.Trim().ToLowerInvariant();
        var rootDomain = ResolvePlatformRootDomain(platformDomain);
        if (rootDomain is null)
            return false;

        var suffix = $".admin.{rootDomain}";
        if (!host.EndsWith(suffix, StringComparison.Ordinal) || host.Length <= suffix.Length)
            return false;

        var candidate = host[..^suffix.Length];
        if (candidate.Contains('.', StringComparison.Ordinal) || !IsValidDnsLabel(candidate))
            return false;

        tenantCode = candidate;
        return true;
    }

    /// <summary>
    /// Classifies whether <paramref name="originUri"/> (<paramref name="canonicalOrigin"/>) matches
    /// an exact configured central origin or canonical central platform origin.
    /// </summary>
    public static CentralOriginKind ClassifyCentralOrigin(
        Uri originUri,
        string canonicalOrigin,
        TenancySettings? tenancySettings,
        bool includeDevOrigin
    )
    {
        var effectiveSettings = tenancySettings ?? new TenancySettings();
        var rootDomain = ResolvePlatformRootDomain(effectiveSettings.PlatformDomain);
        var host =
            originUri.HostNameType == UriHostNameType.IPv6
                ? originUri.Host
                : originUri.Host.ToLowerInvariant();
        var scheme = originUri.Scheme.ToLowerInvariant();

        if (!includeDevOrigin && scheme != Uri.UriSchemeHttps)
            return CentralOriginKind.None;

        var isLoopbackHttp = scheme == Uri.UriSchemeHttp && IsLoopbackHost(host);

        if (scheme == Uri.UriSchemeHttps && originUri.IsDefaultPort)
        {
            var useDefaultCentralHosts = string.IsNullOrWhiteSpace(
                effectiveSettings.PlatformDomain
            );
            if (
                (
                    useDefaultCentralHosts
                    && (
                        string.Equals(host, DefaultAdminDomain, StringComparison.Ordinal)
                        || string.Equals(host, DefaultInternalAdminDomain, StringComparison.Ordinal)
                    )
                )
                || (
                    rootDomain is not null
                    && (
                        string.Equals(host, $"admin.{rootDomain}", StringComparison.Ordinal)
                        || string.Equals(
                            host,
                            $"scripe.admin.{rootDomain}",
                            StringComparison.Ordinal
                        )
                    )
                )
            )
            {
                return CentralOriginKind.AdminPortal;
            }
        }

        if (
            includeDevOrigin
            && TryMatchConfiguredOrigin(
                effectiveSettings.DevFrontendBaseUrl,
                canonicalOrigin,
                effectiveSettings.PlatformDomain,
                includeDevOrigin,
                out var devMatchedIsLoopback
            )
        )
        {
            return devMatchedIsLoopback
                ? CentralOriginKind.DevLoopback
                : CentralOriginKind.AdminPortal;
        }

        if (
            TryMatchConfiguredOrigin(
                effectiveSettings.FrontendBaseUrl,
                canonicalOrigin,
                effectiveSettings.PlatformDomain,
                includeDevOrigin,
                out var feMatchedIsLoopback
            )
        )
        {
            return feMatchedIsLoopback || isLoopbackHttp
                ? CentralOriginKind.DevLoopback
                : CentralOriginKind.AdminPortal;
        }

        if (
            TryMatchConfiguredOrigin(
                effectiveSettings.AuthBaseUrl,
                canonicalOrigin,
                effectiveSettings.PlatformDomain,
                includeDevOrigin,
                out var authMatchedIsLoopback
            )
        )
        {
            return authMatchedIsLoopback || isLoopbackHttp
                ? CentralOriginKind.DevLoopback
                : CentralOriginKind.CentralAuth;
        }

        if (
            TryMatchConfiguredOrigin(
                effectiveSettings.GetEffectiveAuthBaseUrl(),
                canonicalOrigin,
                effectiveSettings.PlatformDomain,
                includeDevOrigin,
                out var effMatchedIsLoopback
            )
        )
        {
            return effMatchedIsLoopback || isLoopbackHttp
                ? CentralOriginKind.DevLoopback
                : CentralOriginKind.CentralAuth;
        }

        return CentralOriginKind.None;
    }

    /// <summary>
    /// Validates a configured URL as an exact origin and compares it against <paramref name="canonicalOrigin"/>
    /// (scheme, host, port, empty path/query/fragment/userinfo).
    /// </summary>
    public static bool TryMatchConfiguredOrigin(
        string? configuredUrl,
        string canonicalOrigin,
        string? platformDomain,
        bool includeDevOrigin,
        out bool configuredIsLoopback
    )
    {
        configuredIsLoopback = false;
        if (string.IsNullOrWhiteSpace(configuredUrl))
            return false;

        if (
            !TryParseStrictOrigin(
                configuredUrl,
                out var cfgUri,
                out var cfgCanonical,
                allowTrailingSlash: true
            ) || cfgUri is null
        )
        {
            return false;
        }

        var cfgScheme = cfgUri.Scheme.ToLowerInvariant();
        if (!includeDevOrigin && (cfgScheme != Uri.UriSchemeHttps || IsLoopbackHost(cfgUri.Host)))
            return false;

        if (
            TryExtractWorkspaceSubdomainTenant(cfgUri.Host, platformDomain, out var code)
            && !string.Equals(code, "scripe", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        configuredIsLoopback = IsLoopbackHost(cfgUri.Host);
        return string.Equals(cfgCanonical, canonicalOrigin, StringComparison.OrdinalIgnoreCase);
    }
}
