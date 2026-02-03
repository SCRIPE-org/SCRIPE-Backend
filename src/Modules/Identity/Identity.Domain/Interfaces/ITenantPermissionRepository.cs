using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository interface for TenantPermission entity
/// </summary>
public interface ITenantPermissionRepository
{
    /// <summary>
    /// Get all permissions assigned to a tenant
    /// </summary>
    Task<List<TenantPermission>> GetByTenantIdAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Get permission IDs available to a tenant
    /// </summary>
    Task<List<Guid>> GetPermissionIdsForTenantAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Add a range of tenant permissions
    /// </summary>
    Task AddRangeAsync(IEnumerable<TenantPermission> tenantPermissions, CancellationToken ct);

    /// <summary>
    /// Check if tenant has a specific permission
    /// </summary>
    Task<bool> TenantHasPermissionAsync(Guid tenantId, Guid permissionId, CancellationToken ct);
}
