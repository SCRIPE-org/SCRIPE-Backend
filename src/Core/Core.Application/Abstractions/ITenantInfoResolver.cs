namespace Core.Application.Abstractions;

/// <summary>
/// Core abstraction for resolving basic tenant information (Name, Code)
/// without requiring a direct dependency on Identity.Domain.
///
/// Used by Entitlements billing/invoicing handlers that need tenant metadata
/// for PDFs, receipts, export reports, and query result enrichment.
///
/// Implementation lives in Identity.Infrastructure where ITenantRepository is available.
/// </summary>
public interface ITenantInfoResolver
{
    /// <summary>
    /// Resolves basic info for a single tenant.
    /// Returns null if the tenant does not exist.
    /// </summary>
    Task<TenantBasicInfo?> GetByIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Batch resolves basic info for multiple tenants.
    /// Returns a dictionary keyed by TenantId; missing tenants are omitted.
    /// </summary>
    Task<Dictionary<Guid, TenantBasicInfo>> GetByIdsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Search tenants by name or code.
    /// Excludes the System/root tenant (Level == 0).
    /// Used by cross-module pickers (e.g., Stripe Connect eligible-tenants dropdown).
    /// </summary>
    Task<IReadOnlyList<TenantBasicInfo>> SearchAsync(
        string? search,
        int maxResults = 50,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves basic info for a tenant by its unique public code.
    /// Returns null if no tenant with that code exists.
    /// Used by public-facing endpoints (e.g., plan browsing by tenant code).
    /// </summary>
    Task<TenantBasicInfo?> GetByCodeAsync(string code, CancellationToken ct = default);

    /// <summary>
    /// Retrieves a deterministic page of active, non-deleted tenants for batch processing
    /// and cross-module backfill operations without arbitrary row caps.
    /// </summary>
    Task<(IReadOnlyList<TenantBasicInfo> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the set of active internal tenant identifiers (e.g., <c>SCRIPE</c>)
    /// so cross-module analytics, Connect onboarding, and commercial KPI queries exclude them.
    /// </summary>
    Task<IReadOnlySet<Guid>> GetInternalTenantIdsAsync(CancellationToken ct = default);
}

/// <summary>
/// Lightweight tenant info record — contains only the fields that
/// cross-module consumers (billing, invoicing, export, subscription emails) actually need.
/// Branding fields are optional and populated only when the tenant has settings configured.
/// </summary>
public record TenantBasicInfo(
    Guid Id,
    string Name,
    string Code,
    string? LogoUrl = null,
    string? PrimaryColor = null,
    string? SecondaryColor = null,
    string? CompanyName = null,
    bool IsInternal = false,
    string? CountryCode = null,
    bool IsActive = true,
    bool IsSuspended = false,
    bool IsDeleted = false
);
