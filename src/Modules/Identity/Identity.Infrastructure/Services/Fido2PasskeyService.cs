using Core.Application.Settings;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Official <c>Fido2NetLib</c> WebAuthn/FIDO2 passkey service enforcing configurable RP ID,
/// strict single-label wildcard origin allowlist validation, 3 attachment modes, UV verification,
/// AAGUID inspection, and signature-counter clone protection.
/// </summary>
public sealed partial class Fido2PasskeyService : IWebAuthnService
{
    private readonly WebAuthnOptions _options;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<Fido2PasskeyService> _logger;
    private readonly bool _allowHttpLocalhost;
    private readonly bool _allowLocalhostFallbackOrigin;
    private readonly ITenantDomainRepository? _tenantDomainRepository;
    private readonly ITenantRepository? _tenantRepository;
    private readonly TenancySettings? _tenancySettings;

    /// <inheritdoc />
    public TimeSpan ChallengeTtl =>
        TimeSpan.FromSeconds(_options.ChallengeTtlSeconds > 0 ? _options.ChallengeTtlSeconds : 300);

    /// <summary>
    /// Initializes a new instance of the <see cref="Fido2PasskeyService"/> class.
    /// </summary>
    public Fido2PasskeyService(
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        ILogger<Fido2PasskeyService> logger,
        IOptions<WebAuthnOptions>? optionsAccessor = null,
        IHostEnvironment? hostEnvironment = null,
        ITenantDomainRepository? tenantDomainRepository = null,
        ITenantRepository? tenantRepository = null,
        IOptions<TenancySettings>? tenancySettings = null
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
        _allowHttpLocalhost = hostEnvironment?.IsDevelopment() ?? IsDevelopmentEnvironment();
        _allowLocalhostFallbackOrigin = IsDevelopmentOrTestingEnvironment(hostEnvironment);
        _tenantDomainRepository = tenantDomainRepository;
        _tenantRepository = tenantRepository;
        _tenancySettings = tenancySettings?.Value;
    }

    private static bool IsDevelopmentOrTestingEnvironment(IHostEnvironment? hostEnvironment)
    {
        if (hostEnvironment is not null)
        {
            return hostEnvironment.IsDevelopment()
                || string.Equals(
                    hostEnvironment.EnvironmentName,
                    "Testing",
                    StringComparison.OrdinalIgnoreCase
                );
        }

        var env =
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        return string.Equals(env, Environments.Development, StringComparison.OrdinalIgnoreCase)
            || string.Equals(env, "Testing", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Evaluates whether <paramref name="origin"/> satisfies at least one configured WebAuthn origin pattern.
    /// </summary>
    /// <param name="origin">Candidate WebAuthn origin (scheme, host, and optional port with no UserInfo, path, query, or fragment).</param>
    /// <param name="allowedOrigins">Configured exact or single-label wildcard origin patterns (for example <c>https://*.admin.scripe.org</c>).</param>
    /// <param name="allowHttpLocalhost">
    /// When <see langword="true"/>, permits explicit <c>http://localhost[:port]</c> and single-label
    /// <c>http://*.localhost[:port]</c> development origins; otherwise non-HTTPS origins are always rejected.
    /// </param>
    /// <returns><see langword="true"/> if <paramref name="origin"/> strictly satisfies the policy; otherwise <see langword="false"/>.</returns>
    public static bool IsOriginAllowed(
        string? origin,
        IEnumerable<string?>? allowedOrigins,
        bool allowHttpLocalhost = false
    )
    {
        if (
            allowedOrigins is null
            || !TryParseStrictOrigin(
                origin,
                allowHttpLocalhost,
                rejectTrailingSlash: true,
                out var normalizedCandidate,
                out var candidateScheme,
                out var candidateHost,
                out var candidatePort
            )
        )
        {
            return false;
        }

        foreach (var rawPattern in allowedOrigins)
        {
            if (string.IsNullOrWhiteSpace(rawPattern))
                continue;

            var trimmedPattern = rawPattern.Trim();
            if (trimmedPattern.Contains('*', StringComparison.Ordinal))
            {
                if (
                    TryMatchWildcardOrigin(
                        candidateScheme,
                        candidateHost,
                        candidatePort,
                        trimmedPattern,
                        allowHttpLocalhost
                    )
                )
                {
                    return true;
                }
            }
            else if (
                TryParseStrictOrigin(
                    trimmedPattern,
                    allowHttpLocalhost,
                    rejectTrailingSlash: false,
                    out var normalizedPattern,
                    out _,
                    out _,
                    out _
                ) && string.Equals(normalizedCandidate, normalizedPattern, StringComparison.Ordinal)
            )
            {
                return true;
            }
        }

        return false;
    }

    private Fido2 CreateFido2Client(
        string? originOverride,
        out string resolvedOrigin,
        out string resolvedRpId,
        bool allowRefererFallback = false
    )
    {
        var allowedPatterns = ResolveAllowedOriginPatterns();
        resolvedOrigin = ResolveAndValidateOrigin(
            originOverride,
            allowedPatterns,
            allowRefererFallback
        );
        resolvedRpId = ResolveAndValidateRpId(resolvedOrigin);

        return BuildFido2Client(resolvedOrigin, resolvedRpId);
    }

    private async Task<(
        Fido2 Client,
        string ResolvedOrigin,
        string ResolvedRpId
    )> CreateFido2ClientAsync(
        string? originOverride,
        bool allowRefererFallback,
        CancellationToken ct
    )
    {
        var allowedPatterns = ResolveAllowedOriginPatterns();
        var (resolvedOrigin, isVerifiedCustomDomain, customHost) =
            await ResolveAndValidateOriginWithCustomDomainsAsync(
                originOverride,
                allowedPatterns,
                allowRefererFallback,
                ct
            );
        var resolvedRpId = isVerifiedCustomDomain
            ? customHost!
            : ResolveAndValidateRpId(resolvedOrigin);

        return (BuildFido2Client(resolvedOrigin, resolvedRpId), resolvedOrigin, resolvedRpId);
    }

    private Fido2 BuildFido2Client(string resolvedOrigin, string resolvedRpId)
    {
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

    private string ResolveAndValidateRpId(string resolvedOrigin)
    {
        if (!Uri.TryCreate(resolvedOrigin, UriKind.Absolute, out var originUri))
        {
            throw new InvalidOperationException(
                $"Invalid resolved WebAuthn origin '{resolvedOrigin}'."
            );
        }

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
            if (
                candidateRpId.Contains('*', StringComparison.Ordinal)
                || (
                    !string.Equals(candidateRpId, "localhost", StringComparison.Ordinal)
                    && !candidateRpId.Contains('.', StringComparison.Ordinal)
                )
            )
            {
                continue;
            }

            if (
                string.Equals(originHost, candidateRpId, StringComparison.Ordinal)
                || originHost.EndsWith("." + candidateRpId, StringComparison.Ordinal)
                || (
                    string.Equals(candidateRpId, "localhost", StringComparison.Ordinal)
                    && IsLoopbackHost(originHost)
                )
            )
            {
                return candidateRpId;
            }
        }

        throw new InvalidOperationException(
            $"WebAuthn origin host '{originHost}' is not compatible with any configured RP ID."
        );
    }
}
