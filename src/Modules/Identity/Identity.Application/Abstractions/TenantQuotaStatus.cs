namespace Identity.Application.Abstractions;

/// <summary>
/// Current quota usage for a tenant.
/// </summary>
/// <param name="CurrentUsers">Current count of tenant users.</param>
/// <param name="MaxUsers">Maximum allowed users (-1 for unlimited).</param>
/// <param name="CurrentRoles">Current count of tenant roles.</param>
/// <param name="MaxRoles">Maximum allowed roles (-1 for unlimited).</param>
/// <param name="CurrentSubTenants">Current count of sub-tenants.</param>
/// <param name="MaxSubTenants">Maximum allowed sub-tenants (-1 for unlimited).</param>
/// <param name="CurrentUserGroups">Current count of user groups.</param>
/// <param name="MaxUserGroups">Maximum allowed user groups (-1 for unlimited).</param>
/// <param name="PooledUsersUsed">Optional used count against parent pooled user quota.</param>
/// <param name="PooledUsersMax">Optional maximum parent pooled user quota (-1 for unlimited).</param>
/// <param name="PooledTenantsUsed">Optional used count against parent pooled tenant quota.</param>
/// <param name="PooledTenantsMax">Optional maximum parent pooled tenant quota (-1 for unlimited).</param>
public record TenantQuotaStatus(
    int CurrentUsers,
    int MaxUsers,
    int CurrentRoles,
    int MaxRoles,
    int CurrentSubTenants,
    int MaxSubTenants,
    int CurrentUserGroups,
    int MaxUserGroups,
    int? PooledUsersUsed = null,
    int? PooledUsersMax = null,
    int? PooledTenantsUsed = null,
    int? PooledTenantsMax = null
)
{
    /// <summary>Gets whether the tenant has reached its user quota.</summary>
    public bool IsOperationalUserQuotaReached => MaxUsers != -1 && CurrentUsers >= MaxUsers;

    /// <summary>Gets whether the tenant has reached its role quota.</summary>
    public bool IsRoleQuotaReached => MaxRoles != -1 && CurrentRoles >= MaxRoles;

    /// <summary>Gets whether the tenant has reached its sub-tenant quota.</summary>
    public bool IsSubTenantQuotaReached =>
        MaxSubTenants != -1 && CurrentSubTenants >= MaxSubTenants;

    /// <summary>Gets whether the tenant has reached its user group quota.</summary>
    public bool IsUserGroupQuotaReached =>
        MaxUserGroups != -1 && CurrentUserGroups >= MaxUserGroups;

    /// <summary>Gets whether the parent pooled user quota has been reached.</summary>
    public bool IsPooledUserQuotaReached =>
        PooledUsersMax.HasValue
        && PooledUsersMax != -1
        && PooledUsersUsed.HasValue
        && PooledUsersUsed >= PooledUsersMax;

    /// <summary>Gets whether the parent pooled tenant quota has been reached.</summary>
    public bool IsPooledTenantQuotaReached =>
        PooledTenantsMax.HasValue
        && PooledTenantsMax != -1
        && PooledTenantsUsed.HasValue
        && PooledTenantsUsed >= PooledTenantsMax;
}
