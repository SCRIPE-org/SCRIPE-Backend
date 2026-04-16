using Core.Application.Abstractions;
using Core.Application.Settings;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Production-ready tenant URL resolver.
///
/// Strategy:
/// - If FrontendBaseUrl contains "localhost" → DEV MODE:
///   Always use FrontendBaseUrl + ?_tenant={code} (subdomains don't work on localhost).
/// - Otherwise → PRODUCTION MODE:
///   Resolve the tenant's primary verified domain and build https://{domain}/...
///   If no primary domain found, falls back to auto-domain ({code}.{platformDomain}).
///   If even that fails, falls back to FrontendBaseUrl + ?_tenant={code}.
/// </summary>
public sealed class TenantUrlResolver : ITenantUrlResolver
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly TenancySettings _tenancySettings;

    public TenantUrlResolver(
        ITenantDomainRepository domainRepo,
        IOptions<TenancySettings> tenancySettings)
    {
        _domainRepo = domainRepo;
        _tenancySettings = tenancySettings.Value;
    }

    /// <inheritdoc />
    public async Task<string> GetFrontendBaseUrlAsync(Guid tenantId, CancellationToken ct = default)
    {
        var baseUrl = _tenancySettings.FrontendBaseUrl.TrimEnd('/');

        // DEV MODE: localhost doesn't support subdomains — always use base URL
        if (IsDevMode(baseUrl))
            return baseUrl;

        // PRODUCTION: Resolve tenant's primary domain
        var domains = await _domainRepo.GetByTenantIdAsync(tenantId, ct);

        // Priority 1: Primary + verified domain (could be custom or auto)
        var primaryDomain = domains
            .Where(d => d.IsPrimary && d.IsVerified)
            .Select(d => d.Domain)
            .FirstOrDefault();

        if (!string.IsNullOrEmpty(primaryDomain))
            return $"https://{primaryDomain}";

        // Priority 2: Auto-generated domain ({code}.{platformDomain})
        var autoDomain = domains
            .Where(d => d.Type == "auto" && d.IsVerified)
            .Select(d => d.Domain)
            .FirstOrDefault();

        if (!string.IsNullOrEmpty(autoDomain))
            return $"https://{autoDomain}";

        // Priority 3: Fallback to base URL
        return baseUrl;
    }

    /// <inheritdoc />
    public async Task<string> GetLoginUrlAsync(Guid tenantId, string tenantCode, CancellationToken ct = default)
    {
        return await GetTenantUrlAsync(tenantId, tenantCode, "login", ct);
    }

    /// <inheritdoc />
    public async Task<string> GetTenantUrlAsync(
        Guid tenantId, string tenantCode, string path, CancellationToken ct = default)
    {
        var baseUrl = _tenancySettings.FrontendBaseUrl.TrimEnd('/');
        path = path.TrimStart('/');

        // DEV MODE: Use query param for tenant scoping
        if (IsDevMode(baseUrl))
        {
            var separator = path.Contains('?') ? "&" : "?";
            return $"{baseUrl}/{path}{separator}_tenant={tenantCode}";
        }

        // PRODUCTION: Use tenant's domain (subdomain-based routing)
        var tenantBaseUrl = await GetFrontendBaseUrlAsync(tenantId, ct);

        // If we resolved a tenant-specific domain, path is all we need
        if (!tenantBaseUrl.Equals(baseUrl, StringComparison.OrdinalIgnoreCase))
            return $"{tenantBaseUrl}/{path}";

        // Fallback: base URL with query param
        var sep = path.Contains('?') ? "&" : "?";
        return $"{baseUrl}/{path}{sep}_tenant={tenantCode}";
    }

    /// <inheritdoc />
    public string GetPlatformUrl(string path)
    {
        var baseUrl = _tenancySettings.FrontendBaseUrl.TrimEnd('/');
        path = path.TrimStart('/');
        return $"{baseUrl}/{path}";
    }

    /// <summary>
    /// Detects dev mode by checking if FrontendBaseUrl is localhost.
    /// </summary>
    private static bool IsDevMode(string baseUrl)
    {
        return baseUrl.Contains("localhost", StringComparison.OrdinalIgnoreCase)
               || baseUrl.Contains("127.0.0.1", StringComparison.Ordinal);
    }
}
