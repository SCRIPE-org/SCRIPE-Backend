using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling role permission repository actions.
/// </summary>
public interface IRolePermissionRepository
{
    /// <summary>Gets all permission assignments belonging to a role.</summary>
    Task<List<RolePermission>> GetByRoleIdAsync(Guid roleId, CancellationToken ct = default);

    /// <summary>Adds a role-permission association.</summary>
    Task AddAsync(RolePermission rolePermission, CancellationToken ct = default);

    /// <summary>Removes a role-permission association.</summary>
    Task DeleteAsync(RolePermission rolePermission, CancellationToken ct = default);

    /// <summary>Gets a specific role-permission association if present.</summary>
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

    /// <summary>
    /// Every non-deleted <see cref="RolePermission"/>, on a non-deleted role, that
    /// carries a non-null restricted-field list for <paramref name="permissionResource"/>
    /// -- across ALL roles in ALL tenants, not scoped to any one caller. Backs Tier 1
    /// field-level-security ruling R6's write-side guard: CustomFields' Create/Update
    /// handlers ask "does ANY role restrict this field" before allowing it to become
    /// required. There is no global IsDeleted query filter in this codebase (Oracle
    /// boolean-filter limitation, see BaseDbContext), so both the row and its role are
    /// filtered explicitly here rather than relying on an ambient filter.
    /// </summary>
    Task<List<RolePermission>> GetActiveWithRestrictedFieldsByResourceAsync(
        string permissionResource,
        CancellationToken ct = default
    );
}
