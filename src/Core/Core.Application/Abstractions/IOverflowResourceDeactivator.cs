namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module interface for deactivating overflow resources when a tenant's
/// edition is downgraded. Implemented by Identity module, consumed by Entitlements.
///
/// Unlike SetAdminActiveCommand (which does permission checks, audit, etc.),
/// this is a system-level batch operation triggered by the overflow policy executor.
/// </summary>
public interface IOverflowResourceDeactivator
{
    /// <summary>
    /// Soft-deactivate excess admins for a tenant (LIFO — most recently created first).
    /// Returns the number of admins deactivated.
    /// </summary>
    Task<int> DeactivateExcessAdminsAsync(
        Guid tenantId,
        int excessCount,
        CancellationToken ct = default
    );

    /// <summary>
    /// Soft-delete excess roles for a tenant (LIFO — most recently created first).
    /// System/default roles are never deleted.
    /// Returns the number of roles soft-deleted.
    /// </summary>
    Task<int> SoftDeleteExcessRolesAsync(
        Guid tenantId,
        int excessCount,
        CancellationToken ct = default
    );

    /// <summary>
    /// Soft-delete excess user groups for a tenant (LIFO).
    /// Returns the number of user groups soft-deleted.
    /// </summary>
    Task<int> SoftDeleteExcessUserGroupsAsync(
        Guid tenantId,
        int excessCount,
        CancellationToken ct = default
    );
}
