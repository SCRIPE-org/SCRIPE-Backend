using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling identity provider repository actions.
/// </summary>
public interface IIdentityProviderRepository : IRepository<IdentityProvider, Guid>
{
    /// <summary>
    /// Get an identity provider by its URL-safe slug within a tenant scope.
    /// </summary>
    Task<IdentityProvider?> GetBySlugAsync(
        string slug,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Check if a slug already exists within the given tenant scope.
    /// </summary>
    Task<bool> SlugExistsAsync(
        string slug,
        Guid? tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all providers enabled for User login for a given tenant.
    /// Mode "inherit": Returns global + tenant-specific. Tenant shadows global by slug.
    /// Mode "custom": Returns ONLY tenant-specific providers.
    /// Used to populate the user login page.
    /// </summary>
    Task<IReadOnlyList<IdentityProvider>> GetEnabledForOperationalUsersAsync(
        Guid? tenantId,
        string mode = "inherit",
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all providers enabled for User login for a given tenant.
    /// Mode "inherit": Returns global + tenant-specific. Tenant shadows global by slug.
    /// Mode "custom": Returns ONLY tenant-specific providers.
    /// Used to populate the user login page.
    /// </summary>
    Task<IReadOnlyList<IdentityProvider>> GetEnabledForCustomerAccountsAsync(
        Guid? tenantId,
        string mode = "inherit",
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated list of identity providers for management UI.
    /// </summary>
    Task<(IReadOnlyList<IdentityProvider> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the total number of identity providers for a specific tenant.
    /// </summary>
    Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default);
}
