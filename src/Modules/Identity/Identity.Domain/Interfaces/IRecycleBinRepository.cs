using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository for accessing soft-deleted entities in the recycle bin.
/// Uses IgnoreQueryFilters() to bypass global soft-delete filters.
/// </summary>
public interface IRecycleBinRepository
{
    /// <summary>
    /// Get all soft-deleted tenants
    /// </summary>
    Task<IReadOnlyList<Tenant>> GetDeletedTenantsAsync(CancellationToken ct = default);

    /// <summary>
    /// Get all soft-deleted admins with their tenant info
    /// </summary>
    Task<IReadOnlyList<Admin>> GetDeletedAdminsAsync(CancellationToken ct = default);

    /// <summary>
    /// Get all soft-deleted users with their tenant info
    /// </summary>
    Task<IReadOnlyList<User>> GetDeletedUsersAsync(CancellationToken ct = default);

    /// <summary>
    /// Get all soft-deleted roles with their tenant info
    /// </summary>
    Task<IReadOnlyList<Role>> GetDeletedRolesAsync(CancellationToken ct = default);

    /// <summary>
    /// Get all soft-deleted user groups with their tenant info
    /// </summary>
    Task<IReadOnlyList<UserGroup>> GetDeletedUserGroupsAsync(CancellationToken ct = default);

    /// <summary>
    /// Restore a soft-deleted tenant by ID
    /// </summary>
    Task<Tenant?> RestoreTenantAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Restore a soft-deleted admin by ID
    /// </summary>
    Task<Admin?> RestoreAdminAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Restore a soft-deleted user by ID
    /// </summary>
    Task<User?> RestoreUserAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Restore a soft-deleted role by ID
    /// </summary>
    Task<Role?> RestoreRoleAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Restore a soft-deleted user group by ID.
    /// If restoreAdmins is true, it also restores admins that were soft-deleted when the group was deleted.
    /// </summary>
    Task<UserGroup?> RestoreUserGroupAsync(
        Guid id,
        bool restoreAdmins = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Cascade-restore all child entities (admins, roles, users) belonging to a tenant.
    /// Also re-applies guardian protection flags on restored roles/admins.
    /// </summary>
    Task<int> CascadeRestoreTenantChildrenAsync(Guid tenantId, CancellationToken ct = default);
}
