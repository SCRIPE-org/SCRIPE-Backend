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
    /// Checks if a new user can be created within the tenant's quota (Identity.CustomerAccounts.MaxPerTenant).
    /// </summary>
    Task<Result> CanCreateCustomerAccountAsync(Guid tenantId, CancellationToken ct = default);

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
