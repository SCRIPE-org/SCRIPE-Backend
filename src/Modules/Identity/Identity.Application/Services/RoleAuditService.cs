using Identity.Domain.Events;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Services;

/// <summary>
/// Default implementation using structured logging.
/// Can be extended to write to database, external audit system, etc.
/// </summary>
public class RoleAuditService : IRoleAuditService
{
    private readonly ILogger<RoleAuditService> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="RoleAuditService"/>.
    /// </summary>
    public RoleAuditService(ILogger<RoleAuditService> logger)
    {
        _logger = logger;
    }

    /// <summary>Logs a role assignment granted to an administrator.</summary>
    public Task LogRoleAssignmentAsync(RoleAssignmentAuditEvent evt, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[AUDIT] Role {RoleId} assigned to Admin {AdminId} by {AssignedBy} for Tenant {TenantId}. InheritToChildren: {Inherit}, ExpiresAt: {ExpiresAt}",
            evt.RoleId,
            evt.AdminId,
            evt.AssignedBy,
            evt.TenantId,
            evt.InheritToChildren,
            evt.ExpiresAt
        );
        return Task.CompletedTask;
    }

    /// <summary>Logs a role removal from an administrator.</summary>
    public Task LogRoleRemovalAsync(RoleRemovalAuditEvent evt, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[AUDIT] Role {RoleId} removed from Admin {AdminId} by {RemovedBy} for Tenant {TenantId}",
            evt.RoleId,
            evt.AdminId,
            evt.RemovedBy,
            evt.TenantId
        );
        return Task.CompletedTask;
    }

    /// <summary>Logs permission additions, removals, and metadata updates applied to a role.</summary>
    public Task LogPermissionsChangeAsync(
        RolePermissionsAuditEvent evt,
        CancellationToken ct = default
    )
    {
        _logger.LogInformation(
            "[AUDIT] Role {RoleId} permissions modified by {ModifiedBy}. Added: {AddedCount}, Removed: {RemovedCount}, Modified: {ModifiedCount}",
            evt.RoleId,
            evt.ModifiedBy,
            evt.AddedPermissionIds.Count,
            evt.RemovedPermissionIds.Count,
            evt.ModifiedPermissionIds?.Count ?? 0
        );
        return Task.CompletedTask;
    }

    /// <summary>Logs lifecycle actions (creation, update, deletion) performed on a role.</summary>
    public Task LogRoleLifecycleAsync(RoleLifecycleAuditEvent evt, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[AUDIT] Role {RoleCode} ({RoleId}) {Action} by {PerformedBy} for Tenant {TenantId}. Priority: {Priority}",
            evt.RoleCode,
            evt.RoleId,
            evt.Action,
            evt.PerformedBy,
            evt.TenantId,
            evt.Priority
        );
        return Task.CompletedTask;
    }

    /// <summary>Logs a scoped synchronization of all role assignments for an administrator.</summary>
    public Task LogAdminRolesSyncAsync(AdminRolesSyncAuditEvent evt, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[AUDIT] Admin {AdminId} roles synced by {PerformedBy}. Added: {AddedCount}, Removed: {RemovedCount}",
            evt.AdminId,
            evt.PerformedBy,
            evt.AddedRoleIds.Count,
            evt.RemovedRoleIds.Count
        );
        return Task.CompletedTask;
    }
}
