namespace Core.Application.Abstractions;

/// <summary>
/// Resolves the frontend URL for a specific tenant.
///
/// Resolution priority:
/// 1. Tenant's PRIMARY verified domain → https://{domain}
/// 2. Tenant's AUTO domain ({code}.{platformDomain}) → https://{code}.{platformDomain}
/// 3. Fallback → TenancySettings.FrontendBaseUrl (for dev / single-domain deployments)
///
/// Used by ALL email handlers to build tenant-specific URLs:
/// - Account setup links
/// - Payment confirmation / welcome emails
/// - Password reset links
/// - Invoice download links
///
/// In DEV mode (FrontendBaseUrl = "http://localhost:3000"), always falls back to
/// localhost with ?_tenant= query param (since subdomains don't work on localhost).
/// In PRODUCTION, uses the tenant's actual subdomain.
/// </summary>
public interface ITenantUrlResolver
{
    /// <summary>
    /// Gets the frontend base URL for a specific tenant.
    /// Returns the full scheme + host (e.g., "https://acme.scripe.org").
    /// In dev mode, returns "http://localhost:3000".
    /// </summary>
    Task<string> GetFrontendBaseUrlAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Builds a complete login URL for a tenant.
    /// In production: "https://acme.scripe.org/login"
    /// In dev: "http://localhost:3000/login?_tenant=ACME"
    /// </summary>
    Task<string> GetLoginUrlAsync(Guid tenantId, string tenantCode, CancellationToken ct = default);

    /// <summary>
    /// Builds a complete URL with path for a tenant.
    /// In production: "https://acme.scripe.org/{path}"
    /// In dev: "http://localhost:3000/{path}?_tenant=ACME"
    /// </summary>
    Task<string> GetTenantUrlAsync(
        Guid tenantId,
        string tenantCode,
        string path,
        CancellationToken ct = default
    );

    /// <summary>
    /// Builds a complete URL using the platform base domain (no tenant context).
    /// Used for system admin account setup emails where there is no tenant.
    /// Returns: "{FrontendBaseUrl}/{path}"
    /// </summary>
    string GetPlatformUrl(string path);
}
