using Microsoft.AspNetCore.Http;

namespace Identity.Infrastructure.Services;

public sealed partial class Fido2PasskeyService
{
    /// <inheritdoc />
    public async Task ValidateCeremonyOriginForTenantAsync(
        string resolvedOrigin,
        Guid? expectedTenantId,
        CancellationToken ct = default
    )
    {
        if (
            !TryParseStrictOrigin(
                resolvedOrigin,
                _allowHttpLocalhost,
                rejectTrailingSlash: false,
                out _,
                out _,
                out var host,
                out _
            )
        )
        {
            throw new InvalidOperationException(
                $"Invalid WebAuthn ceremony origin '{resolvedOrigin}'."
            );
        }

        if (_tenantDomainRepository is not null)
        {
            var domainRecord = await _tenantDomainRepository.GetByDomainAsync(host, ct);
            if (domainRecord is not null)
            {
                var isDomainHealthy =
                    domainRecord.IsVerified
                    && domainRecord.IsActive
                    && !domainRecord.IsDeleted
                    && domainRecord.Tenant
                        is { IsActive: true, IsDeleted: false, IsSuspended: false };
                if (
                    !isDomainHealthy
                    || !expectedTenantId.HasValue
                    || domainRecord.TenantId != expectedTenantId.Value
                )
                {
                    throw new InvalidOperationException(
                        $"WebAuthn ceremony origin '{resolvedOrigin}' is not authorized for the target tenant."
                    );
                }

                return;
            }
        }

        if (!IsCentralPlatformHost(host))
        {
            var adminMarkerIndex = host.IndexOf(".admin.", StringComparison.Ordinal);
            if (adminMarkerIndex > 0)
            {
                var hostTenantCode = host[..adminMarkerIndex];
                if (
                    hostTenantCode.Contains('.', StringComparison.Ordinal)
                    || !expectedTenantId.HasValue
                )
                {
                    throw new InvalidOperationException(
                        $"WebAuthn ceremony origin '{resolvedOrigin}' is not permitted for this principal."
                    );
                }

                if (_tenantRepository is not null)
                {
                    var tenant = await _tenantRepository.GetByIdWithSettingsReadOnlyAsync(
                        expectedTenantId.Value,
                        ct
                    );
                    if (
                        tenant is null
                        || !string.Equals(
                            tenant.Code,
                            hostTenantCode,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        throw new InvalidOperationException(
                            $"WebAuthn ceremony origin '{resolvedOrigin}' does not match the principal tenant."
                        );
                    }
                }
            }
        }
    }

    private async Task<(
        string NormalizedOrigin,
        bool IsVerifiedCustomDomain,
        string? CustomHost
    )> ResolveAndValidateOriginWithCustomDomainsAsync(
        string? originOverride,
        IReadOnlyCollection<string> allowedPatterns,
        bool allowRefererFallback,
        CancellationToken ct
    )
    {
        var candidate = ExtractRawCandidateOrigin(
            originOverride,
            allowedPatterns,
            allowRefererFallback
        );
        if (
            !TryParseStrictOrigin(
                candidate,
                _allowHttpLocalhost,
                rejectTrailingSlash: !allowRefererFallback,
                out var normalizedCandidate,
                out var scheme,
                out var host,
                out _
            )
        )
        {
            throw new InvalidOperationException(
                $"Invalid WebAuthn origin supplied: '{candidate}'."
            );
        }

        if (IsOriginAllowed(normalizedCandidate, allowedPatterns, _allowHttpLocalhost))
        {
            return (normalizedCandidate, false, null);
        }

        if (
            _tenantDomainRepository is not null
            && (scheme == "https" || (_allowHttpLocalhost && IsLoopbackHost(host)))
        )
        {
            var customDomain = await _tenantDomainRepository.GetActiveVerifiedByDomainAsync(
                host,
                ct
            );
            if (
                customDomain is not null
                && customDomain.IsVerified
                && customDomain.IsActive
                && !customDomain.IsDeleted
                && customDomain.Tenant is { IsActive: true, IsDeleted: false, IsSuspended: false }
                && !string.Equals(customDomain.Type, "auto", StringComparison.OrdinalIgnoreCase)
            )
            {
                return (normalizedCandidate, true, host);
            }
        }

        throw new InvalidOperationException(
            $"WebAuthn origin '{normalizedCandidate}' is not permitted by the configured origin allowlist."
        );
    }

    private string ExtractRawCandidateOrigin(
        string? originOverride,
        IReadOnlyCollection<string> allowedPatterns,
        bool allowRefererFallback
    )
    {
        var request = _httpContextAccessor.HttpContext?.Request;
        var hasActiveHttpRequest = HasActiveHttpRequest(request);
        string? headerOrigin = null;

        if (hasActiveHttpRequest && request is not null)
        {
            if (request.Headers.Origin.Count > 1)
            {
                throw new InvalidOperationException(
                    "Multiple WebAuthn Origin headers are not permitted."
                );
            }

            headerOrigin = request.Headers.Origin.FirstOrDefault();
            if (!allowRefererFallback && string.IsNullOrWhiteSpace(headerOrigin))
            {
                throw new InvalidOperationException(
                    "An explicit Origin header matching an allowed origin is required for state-changing WebAuthn ceremonies."
                );
            }

            if (headerOrigin is not null && string.IsNullOrWhiteSpace(headerOrigin))
                throw new InvalidOperationException("Empty WebAuthn Origin header is invalid.");
        }

        if (!string.IsNullOrWhiteSpace(originOverride))
        {
            if (
                !string.IsNullOrWhiteSpace(headerOrigin)
                && !string.Equals(
                    originOverride.Trim().TrimEnd('/'),
                    headerOrigin.Trim().TrimEnd('/'),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                throw new InvalidOperationException(
                    $"WebAuthn Origin header '{headerOrigin}' does not match expected ceremony origin '{originOverride}'."
                );
            }

            return originOverride;
        }

        if (!string.IsNullOrWhiteSpace(headerOrigin))
            return headerOrigin;

        if (!allowRefererFallback)
        {
            throw new InvalidOperationException(
                "An explicit WebAuthn ceremony origin is required for state-changing verification."
            );
        }

        if (hasActiveHttpRequest && request is not null)
        {
            var referer = request.Headers.Referer.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(referer))
            {
                if (!TryExtractOriginFromReferer(referer, out var refererOrigin))
                {
                    throw new InvalidOperationException(
                        $"Invalid WebAuthn Referer header supplied: '{referer}'."
                    );
                }

                return refererOrigin;
            }
        }

        return ResolveDefaultFallbackOrigin(allowedPatterns);
    }

    private bool IsCentralPlatformHost(string normalizedHost)
    {
        if (IsLoopbackHost(normalizedHost))
            return true;

        if (_tenancySettings is not null)
        {
            foreach (
                var configuredUrl in new[]
                {
                    _tenancySettings.FrontendBaseUrl,
                    _tenancySettings.DevFrontendBaseUrl,
                }
            )
            {
                if (
                    !string.IsNullOrWhiteSpace(configuredUrl)
                    && Uri.TryCreate(configuredUrl.Trim(), UriKind.Absolute, out var uri)
                    && string.Equals(uri.Host, normalizedHost, StringComparison.OrdinalIgnoreCase)
                )
                {
                    return true;
                }
            }
        }

        return string.Equals(normalizedHost, "scripe.admin.scripe.org", StringComparison.Ordinal)
            || string.Equals(normalizedHost, "admin.scripe.org", StringComparison.Ordinal);
    }

    private static bool HasActiveHttpRequest(HttpRequest? request) =>
        request is not null
        && (
            !string.IsNullOrEmpty(request.Method)
            || request.Host.HasValue
            || request.Headers.Count > 0
        );
}
