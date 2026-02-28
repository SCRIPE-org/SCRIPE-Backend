namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module interface for querying tenant resource counts.
/// Implemented by the Identity module, consumed by Entitlements for trial snapshots.
/// </summary>
public interface ITenantResourceCountProvider
{
    /// <summary>Get the count of active admins for a tenant.</summary>
    Task<int> GetAdminCountAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Get the count of roles for a tenant.</summary>
    Task<int> GetRoleCountAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Get the count of direct child tenants.</summary>
    Task<int> GetSubTenantCountAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Get the count of user groups for a tenant.</summary>
    Task<int> GetUserGroupCountAsync(Guid tenantId, CancellationToken ct = default);
}
