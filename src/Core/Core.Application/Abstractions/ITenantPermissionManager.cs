namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module interface for managing tenant permission assignments.
/// Defined in Core so Entitlements can assign permissions without depending on Identity.
///
/// Identity.Infrastructure implements this interface.
/// </summary>
public interface ITenantPermissionManager
{
    /// <summary>
    /// Set the full permission set for a tenant based on edition-enabled modules.
    /// This replaces the tenant's existing permission pool with the new set.
    ///
    /// Logic:
    ///   1. Get all permission IDs for the specified modules
    ///   2. Get currently assigned permission IDs for the tenant
    ///   3. Add missing permissions, remove excess permissions
    /// </summary>
    /// <param name="tenantId">The tenant to update</param>
    /// <param name="enabledModules">List of enabled module names (e.g., ["Identity", "Communication"])</param>
    /// <param name="assignedByAdminId">Who is performing this action</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Number of permissions added/removed</returns>
    Task<(int Added, int Removed)> SyncPermissionsForModulesAsync(
        Guid tenantId,
        IEnumerable<string> enabledModules,
        Guid assignedByAdminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Process bundle expansion results: grant and deny permission codes for a tenant.
    /// Codes are dot-separated (e.g. "admins.view"), wildcards supported (e.g. "admins.*").
    /// Identity resolves codes to Permission IDs. Deny always trumps grant.
    /// </summary>
    Task<(int Added, int Removed)> SyncBundlePermissionsAsync(
        Guid tenantId,
        IReadOnlySet<string> grantCodes,
        IReadOnlySet<string> denyCodes,
        Guid assignedByAdminId,
        CancellationToken ct = default
    );
}
