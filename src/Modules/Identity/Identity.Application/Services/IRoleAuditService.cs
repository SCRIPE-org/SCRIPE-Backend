using Identity.Domain.Events;

namespace Identity.Application.Services;

/// <summary>
/// Audit service for logging role-related changes for compliance and security.
/// </summary>
public interface IRoleAuditService
{
    /// <summary>Logs a role assignment granted to an administrator.</summary>
    Task LogRoleAssignmentAsync(RoleAssignmentAuditEvent evt, CancellationToken ct = default);

    /// <summary>Logs a role removal from an administrator.</summary>
    Task LogRoleRemovalAsync(RoleRemovalAuditEvent evt, CancellationToken ct = default);

    /// <summary>Logs permission additions and removals applied to a role.</summary>
    Task LogPermissionsChangeAsync(RolePermissionsAuditEvent evt, CancellationToken ct = default);

    /// <summary>Logs lifecycle actions (creation, update, deletion) performed on a role.</summary>
    Task LogRoleLifecycleAsync(RoleLifecycleAuditEvent evt, CancellationToken ct = default);

    /// <summary>Logs a scoped synchronization of all role assignments for an administrator.</summary>
    Task LogAdminRolesSyncAsync(AdminRolesSyncAuditEvent evt, CancellationToken ct = default);
}
