namespace Core.Application.Abstractions;

/// <summary>
/// Service to resolve effective data scope for current user.
/// Combines Permission.DefaultScope + RolePermission.ScopeOverride.
/// </summary>
public interface IDataScopeService
{
    /// <summary>
    /// Get the effective scope for a permission.
    /// Checks for ScopeOverride from RolePermission, falls back to DefaultScope.
    /// </summary>
    /// <param name="permissionCode">Permission code (e.g., "customer-accounts.view")</param>
    /// <returns>Effective scope: "own", "own_tenant", "hierarchy", "all_tenants"</returns>
    Task<string> GetEffectiveScopeAsync(string permissionCode, CancellationToken ct = default);

    /// <summary>
    /// Check if user can access data in the given scope.
    /// </summary>
    bool CanAccessScope(string requiredScope);

    /// <summary>
    /// Get all tenant IDs the user can access based on their scope.
    /// Returns null for "all_tenants" scope.
    /// </summary>
    Task<IReadOnlyList<Guid>?> GetAccessibleTenantIdsAsync(
        string permissionCode,
        CancellationToken ct = default
    );
}

/// <summary>
/// Data scope constants
/// </summary>
public static class DataScope
{
    /// <summary>Only own records (CreatedBy == CurrentUserId)</summary>
    public const string Own = "own";

    /// <summary>All records in own tenant</summary>
    public const string OwnTenant = "own_tenant";

    /// <summary>All records in own tenant + child tenants</summary>
    public const string Hierarchy = "hierarchy";

    /// <summary>All records in all tenants</summary>
    public const string AllTenants = "all_tenants";

    /// <summary>Records in a specific tenant context (via X-Tenant-Context header)</summary>
    public const string ContextTenant = "context_tenant";
}
