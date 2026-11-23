using Microsoft.AspNetCore.Http;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Ceremony origin allowlist resolution and HTTP <c>Origin</c> / <c>Referer</c> enforcement
/// for <see cref="Fido2PasskeyService"/>.
/// </summary>
public sealed partial class Fido2PasskeyService
{
    private List<string> ResolveAllowedOriginPatterns()
    {
        var patterns = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAddPattern(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return;

            var trimmed = raw.Trim();
            if (trimmed.Contains('*', StringComparison.Ordinal))
            {
                if (
                    TryParseWildcardPattern(
                        trimmed,
                        _allowHttpLocalhost,
                        out var normalizedWildcard,
                        out _,
                        out _,
                        out _
                    ) && seen.Add(normalizedWildcard)
                )
                {
                    patterns.Add(normalizedWildcard);
                }

                return;
            }

            if (
                TryParseStrictOrigin(
                    trimmed,
                    _allowHttpLocalhost,
                    rejectTrailingSlash: false,
                    out var normalizedExact,
                    out _,
                    out _,
                    out _
                ) && seen.Add(normalizedExact)
            )
            {
                patterns.Add(normalizedExact);
            }
        }

        TryAddPattern(_options.Origin);
        foreach (var item in _options.AllowedOrigins)
            TryAddPattern(item);
        foreach (var item in _options.Origins)
            TryAddPattern(item);

        if (patterns.Count == 0)
        {
            if (_allowLocalhostFallbackOrigin && seen.Add("https://localhost:3000"))
            {
                patterns.Add("https://localhost:3000");
            }
            else
            {
                throw new InvalidOperationException(
                    "No valid WebAuthn origins are configured. Configure WebAuthn:Origin or WebAuthn:AllowedOrigins."
                );
            }
        }

        return patterns;
    }

    private string ResolveAndValidateOrigin(
        string? originOverride,
        IReadOnlyCollection<string> allowedPatterns,
        bool allowRefererFallback
    )
    {
        var request = _httpContextAccessor.HttpContext?.Request;
        var hasActiveHttpRequest = HasActiveHttpRequest(request);

        if (!allowRefererFallback)
        {
            return ResolveAndValidateStateChangingOrigin(
                originOverride,
                allowedPatterns,
                request,
                hasActiveHttpRequest
            );
        }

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
            if (headerOrigin is not null && string.IsNullOrWhiteSpace(headerOrigin))
                throw new InvalidOperationException("Empty WebAuthn Origin header is invalid.");
        }

        if (!string.IsNullOrWhiteSpace(originOverride))
        {
            var normalizedOverride = ValidateCandidateOrigin(originOverride, allowedPatterns);
            if (!string.IsNullOrWhiteSpace(headerOrigin))
            {
                var normalizedHeader = ValidateCandidateOrigin(headerOrigin, allowedPatterns);
                if (!string.Equals(normalizedOverride, normalizedHeader, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"WebAuthn origin '{normalizedHeader}' does not match expected ceremony origin '{normalizedOverride}'."
                    );
                }
            }

            return normalizedOverride;
        }

        if (!string.IsNullOrWhiteSpace(headerOrigin))
            return ValidateCandidateOrigin(headerOrigin, allowedPatterns);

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

                return ValidateCandidateOrigin(refererOrigin, allowedPatterns);
            }
        }

        return ResolveDefaultFallbackOrigin(allowedPatterns);
    }

    private string ResolveAndValidateStateChangingOrigin(
        string? originOverride,
        IReadOnlyCollection<string> allowedPatterns,
        HttpRequest? request,
        bool hasActiveHttpRequest
    )
    {
        string? normalizedOverride = null;
        if (!string.IsNullOrWhiteSpace(originOverride))
            normalizedOverride = ValidateCandidateOrigin(originOverride, allowedPatterns);

        if (hasActiveHttpRequest && request is not null)
        {
            if (request.Headers.Origin.Count > 1)
            {
                throw new InvalidOperationException(
                    "Multiple WebAuthn Origin headers are not permitted."
                );
            }

            var headerOrigin = request.Headers.Origin.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(headerOrigin))
            {
                throw new InvalidOperationException(
                    "An explicit Origin header matching an allowed origin is required for state-changing WebAuthn ceremonies."
                );
            }

            var normalizedRequestOrigin = ValidateCandidateOrigin(headerOrigin, allowedPatterns);
            if (
                normalizedOverride is not null
                && !string.Equals(
                    normalizedRequestOrigin,
                    normalizedOverride,
                    StringComparison.Ordinal
                )
            )
            {
                throw new InvalidOperationException(
                    $"WebAuthn Origin header '{normalizedRequestOrigin}' does not match expected ceremony origin '{normalizedOverride}'."
                );
            }

            return normalizedRequestOrigin;
        }

        if (normalizedOverride is not null)
            return normalizedOverride;

        throw new InvalidOperationException(
            "An explicit WebAuthn ceremony origin is required for state-changing verification."
        );
    }

    private string ValidateCandidateOrigin(
        string candidate,
        IReadOnlyCollection<string> allowedPatterns
    )
    {
        if (
            !TryParseStrictOrigin(
                candidate,
                _allowHttpLocalhost,
                rejectTrailingSlash: true,
                out var normalizedCandidate,
                out _,
                out _,
                out _
            )
        )
        {
            throw new InvalidOperationException(
                $"Invalid WebAuthn origin supplied: '{candidate}'."
            );
        }

        if (!IsOriginAllowed(candidate, allowedPatterns, _allowHttpLocalhost))
        {
            throw new InvalidOperationException(
                $"WebAuthn origin '{normalizedCandidate}' is not permitted by the configured origin allowlist."
            );
        }

        return normalizedCandidate;
    }

    private string ResolveDefaultFallbackOrigin(IReadOnlyCollection<string> allowedPatterns)
    {
        if (
            !string.IsNullOrWhiteSpace(_options.Origin)
            && TryParseStrictOrigin(
                _options.Origin.Trim(),
                _allowHttpLocalhost,
                rejectTrailingSlash: false,
                out var defaultOrigin,
                out _,
                out _,
                out _
            )
            && IsOriginAllowed(defaultOrigin, allowedPatterns, _allowHttpLocalhost)
        )
        {
            return defaultOrigin;
        }

        foreach (var pattern in allowedPatterns)
        {
            if (
                !pattern.Contains('*', StringComparison.Ordinal)
                && TryParseStrictOrigin(
                    pattern,
                    _allowHttpLocalhost,
                    rejectTrailingSlash: false,
                    out var exactOrigin,
                    out _,
                    out _,
                    out _
                )
            )
            {
                return exactOrigin;
            }
        }

        throw new InvalidOperationException(
            "Unable to resolve a concrete WebAuthn fallback origin; supply an explicit Origin header."
        );
    }

    private static bool HasActiveHttpRequest(HttpRequest? request) =>
        request is not null
        && (
            !string.IsNullOrEmpty(request.Method)
            || request.Host.HasValue
            || request.Headers.Count > 0
        );
}
