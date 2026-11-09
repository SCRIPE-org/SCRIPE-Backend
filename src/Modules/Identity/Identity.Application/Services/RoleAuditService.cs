using Identity.Domain.Events;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Services;

/// <summary>
/// Audit service for logging role-related changes for compliance and security.
/// </summary>
public interface IRoleAuditService
{
    Task LogRoleAssignmentAsync(RoleAssignmentAuditEvent evt, CancellationToken ct = default);
    Task LogRoleRemovalAsync(RoleRemovalAuditEvent evt, CancellationToken ct = default);
    Task LogPermissionsChangeAsync(RolePermissionsAuditEvent evt, CancellationToken ct = default);
    Task LogRoleLifecycleAsync(RoleLifecycleAuditEvent evt, CancellationToken ct = default);
    Task LogAdminRolesSyncAsync(AdminRolesSyncAuditEvent evt, CancellationToken ct = default);
}

/// <summary>
/// Default implementation using structured logging.
/// Can be extended to write to database, external audit system, etc.
/// </summary>
public class RoleAuditService : IRoleAuditService
{
    private readonly ILogger<RoleAuditService> _logger;

    public RoleAuditService(ILogger<RoleAuditService> logger)
    {
        _logger = logger;
    }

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

    public Task LogPermissionsChangeAsync(
        RolePermissionsAuditEvent evt,
        CancellationToken ct = default
    )
    {
        _logger.LogInformation(
            "[AUDIT] Role {RoleId} permissions modified by {ModifiedBy}. Added: {AddedCount}, Removed: {RemovedCount}",
            evt.RoleId,
            evt.ModifiedBy,
            evt.AddedPermissionIds.Count,
            evt.RemovedPermissionIds.Count
        );
        return Task.CompletedTask;
    }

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
