using System.Net;
using Core.Application.Abstractions;
using Core.Application.Settings;
using Identity.Application.Options;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Bounded-TTL evaluator that verifies incoming custom tenant domain origins against
/// <see cref="ITenantDomainRepository.GetActiveVerifiedByDomainAsync"/> while rejecting
/// platform API/IdP self-origins, unverified or suspended domains, and insecure plain HTTP
/// origins outside localhost development (<c>GAP-02</c>).
/// </summary>
public sealed class VerifiedOriginEvaluator : IVerifiedOriginEvaluator
{
    private const string GenerationCacheKey = "verified-origin:gen";
    private const string EntryPrefix = "verified-origin:host:";
    internal const string AuthOriginEntryPrefix = "auth-origin:domain:";
    private static readonly TimeSpan DefaultCacheTtl = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan GenerationKeyTtl = TimeSpan.FromDays(1);

    private readonly ITenantDomainRepository _domainRepository;
    private readonly ICacheService _cache;
    private readonly IOptions<CentralFederationOptions> _federationOptions;
    private readonly IOptions<TenancySettings> _tenancySettings;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly IConfiguration? _configuration;

    /// <summary>
    /// Initializes a new instance of <see cref="VerifiedOriginEvaluator"/>.
    /// </summary>
    public VerifiedOriginEvaluator(
        ITenantDomainRepository domainRepository,
        ICacheService cache,
        IOptions<CentralFederationOptions> federationOptions,
        IOptions<TenancySettings> tenancySettings,
        IHostEnvironment hostEnvironment,
        IConfiguration? configuration = null
    )
    {
        _domainRepository = domainRepository;
        _cache = cache;
        _federationOptions = federationOptions;
        _tenancySettings = tenancySettings;
        _hostEnvironment = hostEnvironment;
        _configuration = configuration;
    }

    /// <inheritdoc />
    public async Task<bool> IsVerifiedOriginAsync(string? origin, CancellationToken ct = default)
    {
        var federation = _federationOptions.Value;
        if (!federation.Enabled || !federation.EnableDynamicVerifiedDomainCorsAndCsrf)
            return false;

        if (!TryNormalizeAllowedHost(origin, out var normalizedHost))
            return false;

        if (IsForbiddenSelfOrReservedHost(normalizedHost))
            return false;

        var generation = await GetGenerationAsync(ct);
        var cacheKey = BuildEntryKey(generation, normalizedHost);
        var cached = await _cache.GetAsync<string>(cacheKey, ct);
        if (cached is "1")
            return true;
        if (cached is "0")
            return false;

        var record = await _domainRepository.GetActiveVerifiedByDomainAsync(normalizedHost, ct);
        var isTrusted =
            record is not null
            && record.IsVerified
            && record.IsActive
            && !record.IsDeleted
            && record.Tenant is not null
            && record.Tenant.IsActive
            && !record.Tenant.IsDeleted
            && !record.Tenant.IsSuspended;

        await _cache.SetAsync(cacheKey, isTrusted ? "1" : "0", DefaultCacheTtl, ct);
        return isTrusted;
    }

    /// <inheritdoc />
    public async Task EvictDomainAsync(string? domain, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(domain))
            return;

        var normalizedHost = ExtractBareHost(domain);
        if (string.IsNullOrEmpty(normalizedHost))
            return;

        var generation = await GetGenerationAsync(ct);
        await _cache.RemoveAsync(BuildEntryKey(generation, normalizedHost), ct);
        await _cache.RemoveAsync(BuildAuthOriginEntryKey(generation, normalizedHost), ct);
    }

    /// <inheritdoc />
    public async Task EvictTenantDomainsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            return;

        var domains = await _domainRepository.GetByTenantIdAsync(tenantId, ct);
        var generation = await GetGenerationAsync(ct);

        foreach (var domain in domains)
        {
            var normalized = ExtractBareHost(domain.Domain);
            if (!string.IsNullOrEmpty(normalized))
            {
                await _cache.RemoveAsync(BuildEntryKey(generation, normalized), ct);
                await _cache.RemoveAsync(BuildAuthOriginEntryKey(generation, normalized), ct);
            }
        }
    }

    /// <inheritdoc />
    public async Task EvictAllAsync(CancellationToken ct = default)
    {
        var nextGeneration = Guid.NewGuid().ToString("N");
        await _cache.SetAsync(GenerationCacheKey, nextGeneration, GenerationKeyTtl, ct);
    }

    private bool TryNormalizeAllowedHost(string? origin, out string normalizedHost)
    {
        normalizedHost = string.Empty;
        if (string.IsNullOrWhiteSpace(origin))
            return false;

        var trimmed = origin.Trim();
        if (
            !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || !string.Equals(uri.AbsolutePath, "/", StringComparison.Ordinal)
            || trimmed.EndsWith('/')
            || string.IsNullOrWhiteSpace(uri.Host)
        )
            return false;

        var host = uri.Host.Trim().TrimEnd('.').ToLowerInvariant();
        if (IPAddress.TryParse(host, out _))
            return false;

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            if (!uri.IsDefaultPort)
                return false;
        }
        else if (
            string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && (_hostEnvironment.IsDevelopment() || _hostEnvironment.IsEnvironment("Testing"))
            && IsLoopbackOrLocalhostHost(host)
        )
        {
            // Localhost development only; custom tenant domains remain HTTPS-only.
        }
        else
        {
            return false;
        }

        normalizedHost = host;
        return true;
    }

    private bool IsForbiddenSelfOrReservedHost(string host)
    {
        if (
            host.StartsWith("api.", StringComparison.OrdinalIgnoreCase)
            || host.StartsWith("identity.", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        var reservedHosts = new[]
        {
            TryExtractHost(_configuration?["Saml:SpBaseUrl"]),
            TryExtractHost(_configuration?["Saml:IdpEntityId"]),
            TryExtractHost(_configuration?["OpenIddict:Issuer"]),
            TryExtractHost(_configuration?["Authentication:CentralFederation:ApiBaseUrl"]),
        };

        foreach (var reserved in reservedHosts)
        {
            if (
                !string.IsNullOrEmpty(reserved)
                && string.Equals(host, reserved, StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        var platformDomain = _tenancySettings
            .Value.PlatformDomain?.Trim()
            .TrimEnd('.')
            .ToLowerInvariant();
        if (!string.IsNullOrEmpty(platformDomain))
        {
            if (
                string.Equals(host, $"api.{platformDomain}", StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    host,
                    $"identity.{platformDomain}",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    private async Task<string> GetGenerationAsync(CancellationToken ct)
    {
        var generation = await _cache.GetAsync<string>(GenerationCacheKey, ct);
        return string.IsNullOrWhiteSpace(generation) ? "v0" : generation;
    }

    internal static string BuildAuthOriginEntryKey(string generation, string host) =>
        $"{AuthOriginEntryPrefix}{generation}:{host}";

    private static string BuildEntryKey(string generation, string host) =>
        $"{EntryPrefix}{generation}:{host}";

    private static string ExtractBareHost(string value)
    {
        var trimmed = value.Trim();
        if (
            Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
        )
            return uri.Host.Trim().TrimEnd('.').ToLowerInvariant();

        return trimmed.TrimEnd('/').TrimEnd('.').ToLowerInvariant();
    }

    private static string? TryExtractHost(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        return
            Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            && !string.IsNullOrEmpty(uri.Host)
            ? uri.Host.Trim().TrimEnd('.').ToLowerInvariant()
            : null;
    }

    private static bool IsLoopbackOrLocalhostHost(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase);
}
