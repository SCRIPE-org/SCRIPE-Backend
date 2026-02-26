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
    /// Checks if a new role can be created within the tenant's quota.
    /// </summary>
    Task<Result> CanCreateRoleAsync(Guid tenantId, CancellationToken ct = default);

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
    int MaxUserGroups
)
{
    public bool IsAdminQuotaReached => MaxAdmins != -1 && CurrentAdmins >= MaxAdmins;
    public bool IsRoleQuotaReached => MaxRoles != -1 && CurrentRoles >= MaxRoles;
    public bool IsSubTenantQuotaReached =>
        MaxSubTenants != -1 && CurrentSubTenants >= MaxSubTenants;
    public bool IsUserGroupQuotaReached =>
        MaxUserGroups != -1 && CurrentUserGroups >= MaxUserGroups;
}
