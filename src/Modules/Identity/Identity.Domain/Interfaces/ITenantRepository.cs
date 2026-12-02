using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Tenant repository interface
/// </summary>
public interface ITenantRepository : IRepository<Tenant, Guid>
{
    /// <summary>Gets a tenant by its unique code.</summary>
    Task<Tenant?> GetByCodeAsync(string code, CancellationToken ct = default);

    /// <summary>Checks whether a tenant code is already taken by another tenant.</summary>
    Task<bool> CodeExistsAsync(string code, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Gets direct child tenants of the specified parent tenant.</summary>
    Task<IReadOnlyList<Tenant>> GetChildrenAsync(Guid parentId, CancellationToken ct = default);

    /// <summary>Gets the upward/downward hierarchy chain associated with a tenant.</summary>
    Task<IReadOnlyList<Tenant>> GetHierarchyAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Gets the full descendant subtree starting from <paramref name="rootTenantId"/>.</summary>
    Task<IReadOnlyList<Tenant>> GetSubtreeAsync(Guid rootTenantId, CancellationToken ct = default);

    /// <summary>
    /// Get tenant by ID with settings eagerly loaded
    /// </summary>
    Task<Tenant?> GetByIdWithSettingsAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Get paginated list of tenants with server-side filtering.
    /// Supports tenant-scoped filtering via accessibleTenantIds.
    /// </summary>
    /// <param name="accessibleTenantIds">List of tenant IDs user can access, or null for no restriction</param>
    Task<(IReadOnlyList<Tenant> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? parentTenantId = null,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated, server-sorted list of tenants using allowlisted column keys.
    /// </summary>
    Task<(IReadOnlyList<Tenant> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? parentTenantId,
        string? search,
        IReadOnlyList<Guid>? accessibleTenantIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, parentTenantId, search, accessibleTenantIds, ct);

    /// <summary>
    /// Gets all descendant tenants whose HierarchyPath starts with the given path.
    /// </summary>
    Task<IReadOnlyList<Tenant>> GetDescendantsAsync(
        string hierarchyPath,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the count of all descendant tenants.
    /// </summary>
    Task<int> GetDescendantCountAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Gets all descendant tenant IDs using HierarchyPath.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetDescendantIdsAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Count direct child tenants (sub-tenants).
    /// </summary>
    Task<int> CountChildrenAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Count available permissions for a tenant.
    /// </summary>
    Task<int> CountAvailablePermissionsAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Get direct child tenant IDs for multiple parents in a single query.
    /// Used for BFS-level cascade operations.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetDirectChildIdsAsync(
        IEnumerable<Guid> parentIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Lightweight count of tenants matching filters (NO Include/eager loading).
    /// Use this instead of GetPagedAsync when only the count is needed.
    /// </summary>
    Task<int> CountAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Checks whether the specified tenant exists, is not deleted, is active, and is not suspended.
    /// </summary>
    Task<bool> IsActiveTenantAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Gets a paginated list of active, non-deleted, non-suspended tenants authorized for switching/drill-down.
    /// </summary>
    Task<(IReadOnlyList<Tenant> Items, int TotalCount)> GetSwitchablePagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Acquires an exclusive row-level lock on the tenant row (SELECT ... FOR UPDATE).
    /// Call this inside a transaction BEFORE counting resources for quota checks.
    /// This serializes concurrent creates for the same tenant without Serializable isolation.
    /// </summary>
    Task LockTenantForQuotaAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Retrieves identifiers of all non-deleted internal platform tenants.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetInternalTenantIdsAsync(CancellationToken ct = default);

    /// <summary>
    /// Counts customer tenants (<see cref="Identity.Domain.Enums.TenantKind.Customer"/>) within the accessible scope.
    /// </summary>
    Task<int> CountCustomerTenantsAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool activeOnly = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Searches active, non-suspended customer tenants (<see cref="Identity.Domain.Enums.TenantKind.Customer"/>)
    /// for commercial onboarding and lookup consumers.
    /// </summary>
    Task<IReadOnlyList<Tenant>> SearchCustomerTenantsAsync(
        string? search,
        int maxResults = 50,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves the default tenant ID for platform superadmin fallback, preferring an active
    /// non-suspended customer tenant and falling back to another active tenant only when none exist.
    /// </summary>
    Task<Guid?> GetDefaultCatalogTenantIdAsync(CancellationToken ct = default);

    /// <summary>
    /// Loads a read-only non-deleted <see cref="Tenant"/> with its <see cref="TenantSettings"/>,
    /// bypassing ambient tenant filters so hierarchical policy inheritance can traverse ancestors.
    /// </summary>
    Task<Tenant?> GetByIdWithSettingsReadOnlyAsync(Guid id, CancellationToken ct = default);
}
