using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling role permission repository actions.
/// </summary>
public interface IRolePermissionRepository
{
    Task<List<RolePermission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default);
    Task AddAsync(RolePermission rolePermission, CancellationToken ct = default);
    Task DeleteAsync(RolePermission rolePermission, CancellationToken ct = default);
    Task<RolePermission?> GetAsync(Guid roleId, Guid permissionId, CancellationToken ct = default);

    /// <summary>
    /// Remove specified permissions from ALL roles belonging to a tenant.
    /// Used when tenant-level permissions are revoked — cascades to role permissions.
    /// </summary>
    Task<int> RemovePermissionsFromTenantRolesAsync(
        Guid tenantId,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Hard-delete specific permissions from ALL roles in the given tenants.
    /// Uses ExecuteDeleteAsync to bypass soft-delete interceptor and role permission locks.
    /// Used for cascading tenant permission removal through the hierarchy.
    /// </summary>
    Task<int> HardDeletePermissionsFromTenantRolesAsync(
        IEnumerable<Guid> tenantIds,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct = default
    );
}
