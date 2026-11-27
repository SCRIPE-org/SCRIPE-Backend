using Core.Application.Abstractions;
using Core.Application.Settings;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Production-ready tenant URL resolver.
///
/// Strategy:
/// - If running in Development environment OR FrontendBaseUrl contains "localhost":
///   DEV MODE: Always use DevFrontendBaseUrl (http://localhost:3000) + ?_tenant={code}.
/// - Otherwise:
///   PRODUCTION MODE: Resolve the tenant's primary verified domain and build https://{domain}/...
///   If no primary domain found, falls back to auto-domain ({code}.{platformDomain}).
///   If even that fails, falls back to FrontendBaseUrl + ?_tenant={code}.
/// </summary>
public sealed class TenantUrlResolver : ITenantUrlResolver
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly TenancySettings _tenancySettings;
    private readonly IHostEnvironment? _env;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantUrlResolver"/>.
    /// </summary>
    public TenantUrlResolver(
        ITenantDomainRepository domainRepo,
        IOptions<TenancySettings> tenancySettings,
        IHostEnvironment? env = null
    )
    {
        _domainRepo = domainRepo;
        _tenancySettings = tenancySettings.Value;
        _env = env;
    }

    /// <inheritdoc />
    public async Task<string> GetFrontendBaseUrlAsync(Guid tenantId, CancellationToken ct = default)
    {
        var isDev = IsDevMode();
        var devBase = !string.IsNullOrWhiteSpace(_tenancySettings.DevFrontendBaseUrl)
            ? _tenancySettings.DevFrontendBaseUrl.TrimEnd('/')
            : "http://localhost:3000";

        // DEV MODE: localhost doesn't support subdomains — always use dev base URL
        if (isDev)
            return devBase;

        var baseUrl = _tenancySettings.FrontendBaseUrl.TrimEnd('/');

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
    public async Task<string> GetLoginUrlAsync(
        Guid tenantId,
        string tenantCode,
        CancellationToken ct = default
    )
    {
        return await GetTenantUrlAsync(tenantId, tenantCode, "login", ct);
    }

    /// <inheritdoc />
    public async Task<string> GetTenantUrlAsync(
        Guid tenantId,
        string tenantCode,
        string path,
        CancellationToken ct = default
    )
    {
        path = path.TrimStart('/');

        // DEV MODE: Use query param for tenant scoping
        if (IsDevMode())
        {
            var devBase = !string.IsNullOrWhiteSpace(_tenancySettings.DevFrontendBaseUrl)
                ? _tenancySettings.DevFrontendBaseUrl.TrimEnd('/')
                : "http://localhost:3000";
            return AppendTenantQueryPreservingFragment($"{devBase}/{path}", tenantCode);
        }

        var baseUrl = _tenancySettings.FrontendBaseUrl.TrimEnd('/');

        // PRODUCTION: Use tenant's domain (subdomain-based routing)
        var tenantBaseUrl = await GetFrontendBaseUrlAsync(tenantId, ct);

        // If we resolved a tenant-specific domain, path is all we need
        if (!tenantBaseUrl.Equals(baseUrl, StringComparison.OrdinalIgnoreCase))
            return $"{tenantBaseUrl}/{path}";

        // Fallback: base URL with query param (fragment must always remain at the end)
        return AppendTenantQueryPreservingFragment($"{baseUrl}/{path}", tenantCode);
    }

    private static string AppendTenantQueryPreservingFragment(string url, string tenantCode)
    {
        var hashIndex = url.IndexOf('#', StringComparison.Ordinal);
        var beforeHash = hashIndex >= 0 ? url[..hashIndex] : url;
        var fragment = hashIndex >= 0 ? url[hashIndex..] : string.Empty;
        var separator = beforeHash.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        return $"{beforeHash}{separator}_tenant={Uri.EscapeDataString(tenantCode)}{fragment}";
    }

    /// <inheritdoc />
    public string GetPlatformUrl(string path)
    {
        path = path.TrimStart('/');
        var baseUrl = IsDevMode()
            ? (
                !string.IsNullOrWhiteSpace(_tenancySettings.DevFrontendBaseUrl)
                    ? _tenancySettings.DevFrontendBaseUrl.TrimEnd('/')
                    : "http://localhost:3000"
            )
            : _tenancySettings.FrontendBaseUrl.TrimEnd('/');

        return $"{baseUrl}/{path}";
    }

    /// <summary>
    /// Detects dev mode by checking if environment is Development or FrontendBaseUrl is localhost.
    /// </summary>
    private bool IsDevMode()
    {
        if (_env != null && _env.IsDevelopment())
            return true;

        var baseUrl = _tenancySettings.FrontendBaseUrl;
        return baseUrl.Contains("localhost", StringComparison.OrdinalIgnoreCase)
            || baseUrl.Contains("127.0.0.1", StringComparison.Ordinal);
    }
}
