using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling tenant permission repository actions.
/// </summary>
public interface ITenantPermissionRepository
{
    /// <summary>
    /// Get all permissions assigned to a tenant (excludes soft-deleted)
    /// </summary>
    Task<List<TenantPermission>> GetByTenantIdAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Get permission IDs available to a tenant (excludes soft-deleted)
    /// </summary>
    Task<List<Guid>> GetPermissionIdsForTenantAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Get ALL tenant permissions INCLUDING soft-deleted ones.
    /// Required for resurrection logic to avoid unique constraint violations.
    /// </summary>
    Task<List<TenantPermission>> GetAllIncludingDeletedAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Add a range of tenant permissions
    /// </summary>
    Task AddRangeAsync(IEnumerable<TenantPermission> tenantPermissions, CancellationToken ct);

    /// <summary>
    /// Add a single tenant permission
    /// </summary>
    Task AddAsync(TenantPermission tenantPermission, CancellationToken ct);

    /// <summary>
    /// Delete a tenant permission by composite key (TenantId + PermissionId)
    /// </summary>
    Task DeleteAsync(Guid tenantId, Guid permissionId, CancellationToken ct);

    /// <summary>
    /// Check if tenant has a specific permission
    /// </summary>
    Task<bool> TenantHasPermissionAsync(Guid tenantId, Guid permissionId, CancellationToken ct);

    /// <summary>
    /// Hard delete ALL permissions for a tenant (ignoring soft-delete filters).
    /// Used for clean re-assignment to avoid unique constraint violations.
    /// </summary>
    Task<int> RemoveAllDirectAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Hard-delete specific permissions from multiple tenants.
    /// Uses ExecuteDeleteAsync to bypass soft-delete interceptor.
    /// Used for cascading permission removal through the tenant hierarchy.
    /// </summary>
    Task<int> HardDeletePermissionsFromTenantsAsync(
        IEnumerable<Guid> tenantIds,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct
    );

    /// <summary>
    /// Returns the subset of tenantIds that have at least one of the given permissions.
    /// Used for BFS early termination — skip levels where no tenant has the removed perms.
    /// </summary>
    Task<IReadOnlyList<Guid>> FilterTenantIdsHavingAnyPermissionsAsync(
        IEnumerable<Guid> tenantIds,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct
    );
}
