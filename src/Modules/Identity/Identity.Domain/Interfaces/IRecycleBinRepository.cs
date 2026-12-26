using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository for accessing soft-deleted entities in the recycle bin.
/// Uses IgnoreQueryFilters() to bypass global soft-delete filters. Every method below except
/// the Tenant-targeted ones takes an explicit tenantId — when non-null, callers see and can
/// only restore rows belonging to that tenant. Tenant-targeted methods (GetDeletedTenantsAsync,
/// RestoreTenantAsync, CascadeRestoreTenantChildrenAsync) have no tenant scope of their own
/// (Tenant is the tenant root) and are restricted to platform-admin callers at the handler
/// layer instead. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-9.
/// </summary>
public interface IRecycleBinRepository
{
    /// <summary>
    /// Get all soft-deleted tenants. Platform-admin only — see class remarks.
    /// </summary>
    Task<IReadOnlyList<Tenant>> GetDeletedTenantsAsync(CancellationToken ct = default);

    /// <summary>
    /// Get soft-deleted admins with their tenant info. tenantId null means unrestricted
    /// (platform-admin) scope; non-null restricts to that tenant only.
    /// </summary>
    Task<IReadOnlyList<global::Identity.Domain.Entities.User>> GetDeletedAdminsAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get soft-deleted users with their tenant info. tenantId null means unrestricted
    /// (platform-admin) scope; non-null restricts to that tenant only.
    /// </summary>
    Task<IReadOnlyList<CustomerAccount>> GetDeletedCustomerAccountsAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get soft-deleted roles with their tenant info. tenantId null means unrestricted
    /// (platform-admin) scope; non-null restricts to that tenant only.
    /// </summary>
    Task<IReadOnlyList<Role>> GetDeletedRolesAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get soft-deleted user groups with their tenant info. tenantId null means unrestricted
    /// (platform-admin) scope; non-null restricts to that tenant only.
    /// </summary>
    Task<IReadOnlyList<UserGroup>> GetDeletedUserGroupsAsync(
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Restore a soft-deleted tenant by ID. Platform-admin only — see class remarks.
    /// </summary>
    Task<Tenant?> RestoreTenantAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Restore a soft-deleted admin by ID. When tenantId is non-null, only restores if the
    /// admin belongs to that tenant (returns null otherwise, same as not-found).
    /// </summary>
    Task<global::Identity.Domain.Entities.User?> RestoreAdminAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Restore a soft-deleted user by ID. When tenantId is non-null, only restores if the
    /// user belongs to that tenant (returns null otherwise, same as not-found).
    /// </summary>
    Task<CustomerAccount?> RestoreCustomerAccountAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Restore a soft-deleted role by ID. When tenantId is non-null, only restores if the
    /// role belongs to that tenant (returns null otherwise, same as not-found).
    /// </summary>
    Task<Role?> RestoreRoleAsync(Guid id, Guid? tenantId = null, CancellationToken ct = default);

    /// <summary>
    /// Restore a soft-deleted user group by ID. When tenantId is non-null, only restores if
    /// the group belongs to that tenant (returns null otherwise, same as not-found).
    /// If restoreUsers is true, it also restores users that were soft-deleted when the group was deleted.
    /// </summary>
    Task<UserGroup?> RestoreUserGroupAsync(
        Guid id,
        bool restoreUsers = false,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Cascade-restore all child entities (admins, roles, users) belonging to a tenant.
    /// Also re-applies guardian protection flags on restored roles/admins.
    /// Platform-admin only — see class remarks.
    /// </summary>
    Task<int> CascadeRestoreTenantChildrenAsync(Guid tenantId, CancellationToken ct = default);
}
