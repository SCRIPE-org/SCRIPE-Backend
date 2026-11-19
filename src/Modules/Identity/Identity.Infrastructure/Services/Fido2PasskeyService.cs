using Fido2NetLib;
using Fido2NetLib.Objects;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Passkey;
using Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Official <c>Fido2NetLib</c> WebAuthn/FIDO2 passkey service enforcing configurable RP ID,
/// strict origin allowlist validation, 3 attachment modes, UV verification, AAGUID inspection,
/// and signature-counter clone protection.
/// </summary>
public sealed partial class Fido2PasskeyService : IWebAuthnService
{
    private readonly WebAuthnOptions _options;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<Fido2PasskeyService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="Fido2PasskeyService"/> class.
    /// </summary>
    public Fido2PasskeyService(
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        ILogger<Fido2PasskeyService> logger,
        IOptions<WebAuthnOptions>? optionsAccessor = null
    )
    {
        if (optionsAccessor?.Value is not null)
        {
            _options = optionsAccessor.Value;
        }
        else
        {
            _options = new WebAuthnOptions();
            configuration.GetSection(WebAuthnOptions.SectionName).Bind(_options);
        }

        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    private Fido2 CreateFido2Client(
        string? originOverride,
        out string resolvedOrigin,
        out string resolvedRpId
    )
    {
        var allowedOrigins = ResolveAllowedOrigins();
        resolvedOrigin = ResolveAndValidateOrigin(originOverride, allowedOrigins);
        resolvedRpId = ResolveAndValidateRpId(resolvedOrigin);

        // Bind Origins strictly to the resolved ceremony origin when verified/selected,
        // preventing cross-origin ceremony substitution while honoring configured allowlists.
        var ceremonyOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            resolvedOrigin,
        };

        var config = new Fido2Configuration
        {
            RPID = resolvedRpId,
            RPName = string.IsNullOrWhiteSpace(_options.RpName) ? "SCRIPE" : _options.RpName.Trim(),
            Origins = ceremonyOrigins,
            ChallengeSize = 32,
            Timeout = (uint)Math.Max(15000, _options.Timeout),
            BackupEligibleCredentialPolicy = Fido2Configuration.CredentialBackupPolicy.Allowed,
            BackedUpCredentialPolicy = Fido2Configuration.CredentialBackupPolicy.Allowed,
        };

        return new Fido2(config);
    }

    private HashSet<string> ResolveAllowedOrigins()
    {
        var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? raw)
        {
            if (TryNormalizeOrigin(raw, out var normalized))
                origins.Add(normalized);
        }

        TryAdd(_options.Origin);
        foreach (var item in _options.AllowedOrigins)
            TryAdd(item);
        foreach (var item in _options.Origins)
            TryAdd(item);

        if (origins.Count == 0)
            origins.Add("https://localhost:3000");

        return origins;
    }

    private string ResolveAndValidateOrigin(string? originOverride, HashSet<string> allowedOrigins)
    {
        var candidate = originOverride;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            var request = _httpContextAccessor.HttpContext?.Request;
            if (request is not null)
            {
                candidate = request.Headers.Origin.FirstOrDefault();
                if (string.IsNullOrWhiteSpace(candidate))
                    candidate = request.Headers.Referer.FirstOrDefault();
            }
        }

        if (!string.IsNullOrWhiteSpace(candidate))
        {
            if (!TryNormalizeOrigin(candidate, out var normalizedCandidate))
            {
                throw new InvalidOperationException(
                    $"Invalid WebAuthn origin supplied: '{candidate}'."
                );
            }

            if (!allowedOrigins.Contains(normalizedCandidate))
            {
                throw new InvalidOperationException(
                    $"WebAuthn origin '{normalizedCandidate}' is not permitted by the configured origin allowlist."
                );
            }

            return normalizedCandidate;
        }

        return TryNormalizeOrigin(_options.Origin, out var defaultOrigin)
            ? defaultOrigin
            : allowedOrigins.First();
    }

    private string ResolveAndValidateRpId(string resolvedOrigin)
    {
        if (!Uri.TryCreate(resolvedOrigin, UriKind.Absolute, out var originUri))
            throw new InvalidOperationException(
                $"Invalid resolved WebAuthn origin '{resolvedOrigin}'."
            );

        var originHost = originUri.Host.Trim().ToLowerInvariant();
        var allowedRpIds = new List<string>();

        if (!string.IsNullOrWhiteSpace(_options.RpId))
            allowedRpIds.Add(_options.RpId.Trim().ToLowerInvariant());

        foreach (var rp in _options.AllowedRpIds)
        {
            if (!string.IsNullOrWhiteSpace(rp))
                allowedRpIds.Add(rp.Trim().ToLowerInvariant());
        }

        if (allowedRpIds.Count == 0)
            return originHost;

        foreach (var candidateRpId in allowedRpIds.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.Equals(originHost, candidateRpId, StringComparison.Ordinal))
                return candidateRpId;

            if (originHost.EndsWith("." + candidateRpId, StringComparison.Ordinal))
                return candidateRpId;

            if (
                string.Equals(candidateRpId, "localhost", StringComparison.Ordinal)
                && (originHost == "127.0.0.1" || originHost == "::1" || originHost == "[::1]")
            )
            {
                return candidateRpId;
            }
        }

        throw new InvalidOperationException(
            $"WebAuthn origin host '{originHost}' is not compatible with any configured RP ID."
        );
    }

    private static bool TryNormalizeOrigin(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri))
            return false;

        if (
            !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        normalized = uri.IsDefaultPort
            ? $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}"
            : $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}:{uri.Port}";

        return true;
    }
}
