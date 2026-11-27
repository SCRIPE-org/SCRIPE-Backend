using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository for TenantDomain entity — manages domain CRUD and lookups.
/// </summary>
public interface ITenantDomainRepository : IRepository<TenantDomain, Guid>
{
    /// <summary>
    /// Find a non-deleted domain record by its domain name (case-insensitive) for management,
    /// redirect-loop validation, and public branding/status resolution (may include unverified
    /// or suspended-tenant domains). Includes Tenant + Settings for branding resolution.
    /// </summary>
    Task<TenantDomain?> GetByDomainAsync(string domain, CancellationToken ct = default);

    /// <summary>
    /// Find a verified, active, non-deleted domain record whose owning tenant is active,
    /// non-deleted, and non-suspended (case-insensitive). Fail-closed for security trust checks
    /// such as redirect allowlisting and verified origin evaluation.
    /// </summary>
    Task<TenantDomain?> GetActiveVerifiedByDomainAsync(
        string domain,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all domains belonging to a tenant.
    /// </summary>
    Task<IReadOnlyList<TenantDomain>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Check if a domain already exists (for uniqueness validation).
    /// </summary>
    Task<bool> DomainExistsAsync(
        string domain,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find any domain record by its domain name (case-insensitive), including soft-deleted ones.
    /// Used for conflict detection and resurrecting soft-deleted domains.
    /// </summary>
    Task<TenantDomain?> GetAnyByDomainAsync(string domain, CancellationToken ct = default);

    /// <summary>
    /// Count custom domains for a tenant (excludes auto-generated).
    /// </summary>
    Task<int> CountCustomDomainsAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Soft-delete all domains belonging to a tenant.
    /// GAP-M6: Used by DeleteTenantCommandHandler to release domain names on tenant deletion,
    /// allowing those domains to be reclaimed and used by new tenants.
    /// Returns the count of domains soft-deleted.
    /// </summary>
    Task<int> SoftDeleteAllForTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Returns tracked custom verified active domains for periodic DNS ownership revalidation.
    /// </summary>
    Task<IReadOnlyList<TenantDomain>> GetActiveVerifiedCustomDomainsAsync(
        CancellationToken ct = default
    );
}
