namespace Identity.Application.Abstractions;

/// <summary>
/// Current quota usage for a tenant.
/// </summary>
/// <param name="CurrentAdmins">Current count of tenant admins.</param>
/// <param name="MaxAdmins">Maximum allowed admins (-1 for unlimited).</param>
/// <param name="CurrentRoles">Current count of tenant roles.</param>
/// <param name="MaxRoles">Maximum allowed roles (-1 for unlimited).</param>
/// <param name="CurrentSubTenants">Current count of sub-tenants.</param>
/// <param name="MaxSubTenants">Maximum allowed sub-tenants (-1 for unlimited).</param>
/// <param name="CurrentUserGroups">Current count of user groups.</param>
/// <param name="MaxUserGroups">Maximum allowed user groups (-1 for unlimited).</param>
/// <param name="PooledAdminsUsed">Optional used count against parent pooled admin quota.</param>
/// <param name="PooledAdminsMax">Optional maximum parent pooled admin quota (-1 for unlimited).</param>
/// <param name="PooledTenantsUsed">Optional used count against parent pooled tenant quota.</param>
/// <param name="PooledTenantsMax">Optional maximum parent pooled tenant quota (-1 for unlimited).</param>
public record TenantQuotaStatus(
    int CurrentAdmins,
    int MaxAdmins,
    int CurrentRoles,
    int MaxRoles,
    int CurrentSubTenants,
    int MaxSubTenants,
    int CurrentUserGroups,
    int MaxUserGroups,
    int? PooledAdminsUsed = null,
    int? PooledAdminsMax = null,
    int? PooledTenantsUsed = null,
    int? PooledTenantsMax = null
)
{
    /// <summary>Gets whether the tenant has reached its admin quota.</summary>
    public bool IsAdminQuotaReached => MaxAdmins != -1 && CurrentAdmins >= MaxAdmins;

    /// <summary>Gets whether the tenant has reached its role quota.</summary>
    public bool IsRoleQuotaReached => MaxRoles != -1 && CurrentRoles >= MaxRoles;

    /// <summary>Gets whether the tenant has reached its sub-tenant quota.</summary>
    public bool IsSubTenantQuotaReached =>
        MaxSubTenants != -1 && CurrentSubTenants >= MaxSubTenants;

    /// <summary>Gets whether the tenant has reached its user group quota.</summary>
    public bool IsUserGroupQuotaReached =>
        MaxUserGroups != -1 && CurrentUserGroups >= MaxUserGroups;

    /// <summary>Gets whether the parent pooled admin quota has been reached.</summary>
    public bool IsPooledAdminQuotaReached =>
        PooledAdminsMax.HasValue
        && PooledAdminsMax != -1
        && PooledAdminsUsed.HasValue
        && PooledAdminsUsed >= PooledAdminsMax;

    /// <summary>Gets whether the parent pooled tenant quota has been reached.</summary>
    public bool IsPooledTenantQuotaReached =>
        PooledTenantsMax.HasValue
        && PooledTenantsMax != -1
        && PooledTenantsUsed.HasValue
        && PooledTenantsUsed >= PooledTenantsMax;
}
