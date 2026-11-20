using Core.Application.Common;

namespace Identity.Application.Abstractions;

/// <summary>
/// Guardian service for tenant protection rules.
/// Validates operations that could leave a tenant without admins or super admin roles.
/// </summary>
public interface ITenantGuardianService
{
    /// <summary>
    /// Validates whether an admin can be deleted.
    /// Blocks: protected admins, last super admin in tenant.
    /// </summary>
    Task<Result> ValidateAdminDeletion(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Validates whether an admin can be transferred to another tenant.
    /// Blocks: protected admins, last super admin in source tenant.
    /// </summary>
    Task<Result> ValidateAdminTransfer(
        Guid adminId,
        Guid targetTenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates whether an admin can have a role removed.
    /// Blocks if removing super admin role would leave tenant with no super admin.
    /// </summary>
    Task<Result> ValidateAdminRoleRemoval(
        Guid adminId,
        Guid roleId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates whether an admin can be deactivated.
    /// Blocks if this is the last active super admin in tenant.
    /// </summary>
    Task<Result> ValidateAdminDeactivation(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Validates whether a role can be deleted.
    /// Blocks: non-deletable, super admin, default roles.
    /// </summary>
    Task<Result> ValidateRoleDeletion(Guid roleId, CancellationToken ct = default);

    /// <summary>
    /// Validates whether a role's permissions can be modified.
    /// Blocks: permission-locked roles.
    /// </summary>
    Task<Result> ValidateRolePermissionChange(Guid roleId, CancellationToken ct = default);

    /// <summary>
    /// Validates whether a tenant can be deleted (directly or as part of a cascade).
    /// Blocks: internal company workspaces.
    /// </summary>
    /// <param name="tenantId">The unique identifier of the target tenant.</param>
    /// <param name="ct">Cancellation token for the asynchronous validation operation.</param>
    /// <returns>A <see cref="Result"/> indicating whether the tenant may be deleted.</returns>
    Task<Result> ValidateTenantDeletion(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Validates whether a tenant can be updated with the requested activation flag.
    /// Blocks: deactivating internal company workspaces.
    /// </summary>
    /// <param name="tenantId">The unique identifier of the target tenant.</param>
    /// <param name="requestedIsActive">The requested active status from the update command.</param>
    /// <param name="ct">Cancellation token for the asynchronous validation operation.</param>
    /// <returns>A <see cref="Result"/> indicating whether the activation update is permitted.</returns>
    Task<Result> ValidateTenantDeactivation(
        Guid tenantId,
        bool requestedIsActive,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates whether a tenant's permission pool can be modified directly.
    /// Blocks: overwriting internal company workspace permissions directly.
    /// </summary>
    /// <param name="tenantId">The unique identifier of the target tenant.</param>
    /// <param name="ct">Cancellation token for the asynchronous validation operation.</param>
    /// <returns>A <see cref="Result"/> indicating whether the permission pool mutation is permitted.</returns>
    Task<Result> ValidateTenantPermissionMutation(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Recalculates the IsLastSuperAdminInTenant flag for all admins in a tenant.
    /// Should be called after admin create/delete/transfer/role change.
    /// </summary>
    Task RecalculateLastSuperAdminFlags(Guid? tenantId, CancellationToken ct = default);
}
