using Core.Application.Common;

namespace Identity.Application.Abstractions;

/// <summary>
/// Enforces tenant quota limits for admins, roles, user groups, and sub-tenants.
/// Settings are inherited from parent tenant if not overridden.
/// </summary>
public interface ITenantQuotaService
{
    /// <summary>
    /// Checks if a new admin can be created within the tenant's quota.
    /// </summary>
    Task<Result> CanCreateAdminAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Checks if a new user can be created within the tenant's quota (Identity.Users.MaxPerTenant).
    /// </summary>
    Task<Result> CanCreateUserAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Checks if a new role can be created within the tenant's quota.
    /// </summary>
    Task<Result> CanCreateRoleAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Checks if a new identity provider can be created within the tenant's quota.
    /// </summary>
    Task<Result> CanCreateIdentityProviderAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Checks if a new OAuth application can be created within the tenant's quota.
    /// </summary>
    Task<Result> CanCreateOAuthApplicationAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Checks if a new sub-tenant can be created within the parent's quota.
    /// </summary>
    Task<Result> CanCreateSubTenantAsync(Guid parentTenantId, CancellationToken ct = default);

    /// <summary>
    /// Checks if a new user group can be created within the tenant's quota.
    /// </summary>
    Task<Result> CanCreateUserGroupAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Gets the current usage vs quota for a tenant.
    /// Used for displaying quota status on the settings page.
    /// </summary>
    Task<TenantQuotaStatus> GetQuotaStatusAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Called after a quotable resource is successfully created.
    /// Updates the QuotaCounter for the tenant (if counter infrastructure is available).
    /// </summary>
    /// <param name="tenantId">Tenant that owns the created resource.</param>
    /// <param name="resourceType">Type of resource: "admin", "role", "subtenant", "usergroup".</param>
    Task OnResourceCreatedAsync(Guid tenantId, string resourceType, CancellationToken ct = default);

    /// <summary>
    /// Called after a quotable resource is deleted.
    /// Updates the QuotaCounter for the tenant (if counter infrastructure is available).
    /// </summary>
    /// <param name="tenantId">Tenant that owns the deleted resource.</param>
    /// <param name="resourceType">Type of resource: "admin", "role", "subtenant", "usergroup".</param>
    Task OnResourceDeletedAsync(Guid tenantId, string resourceType, CancellationToken ct = default);
}

/// <summary>
/// Current quota usage for a tenant
/// </summary>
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
    public bool IsAdminQuotaReached => MaxAdmins != -1 && CurrentAdmins >= MaxAdmins;
    public bool IsRoleQuotaReached => MaxRoles != -1 && CurrentRoles >= MaxRoles;
    public bool IsSubTenantQuotaReached =>
        MaxSubTenants != -1 && CurrentSubTenants >= MaxSubTenants;
    public bool IsUserGroupQuotaReached =>
        MaxUserGroups != -1 && CurrentUserGroups >= MaxUserGroups;
    public bool IsPooledAdminQuotaReached =>
        PooledAdminsMax.HasValue
        && PooledAdminsMax != -1
        && PooledAdminsUsed.HasValue
        && PooledAdminsUsed >= PooledAdminsMax;
    public bool IsPooledTenantQuotaReached =>
        PooledTenantsMax.HasValue
        && PooledTenantsMax != -1
        && PooledTenantsUsed.HasValue
        && PooledTenantsUsed >= PooledTenantsMax;
}
