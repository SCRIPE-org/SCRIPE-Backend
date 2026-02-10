using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Create a new tenant with available permissions and auto-created roles
/// </summary>
public sealed record CreateTenantCommand(
    string Name,
    string Code,
    string? ParentTenantId,
    string? Description,
    string? Address,
    List<string>? AvailablePermissionIds = null // Encrypted permission IDs to assign to tenant
) : ICommand<string>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Create;
    public string AuditEntityType => "Tenant";
}

/// <summary>
/// Update an existing tenant
/// </summary>
public sealed record UpdateTenantCommand(
    string Id,
    string Name,
    string? Description,
    string? Address,
    bool IsActive
) : ICommand, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "Tenant";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Delete a tenant (soft delete)
/// </summary>
/// <param name="Id">Encrypted tenant ID</param>
/// <param name="CascadeChildren">If true, soft delete all descendant tenants, their admins, and roles</param>
public sealed record DeleteTenantCommand(string Id, bool CascadeChildren = false)
    : ICommand,
        IAuditedCommand
{
    public string AuditEventType =>
        CascadeChildren ? AuditEventTypes.BulkTenantCascadeDelete : AuditEventTypes.Delete;
    public string AuditEntityType => "Tenant";
    public string? AuditEntityId => Id;
}

/// <summary>
/// Update a tenant's available permissions
/// Validates that requested permissions are subset of parent's permissions (or all for system admin)
/// </summary>
/// <param name="TenantId">Encrypted tenant ID</param>
/// <param name="PermissionIds">List of encrypted permission IDs to assign</param>
public sealed record UpdateTenantPermissionsCommand(string TenantId, List<string> PermissionIds)
    : ICommand,
        IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.TenantPermissionsUpdated;
    public string AuditEntityType => "Tenant";
    public string? AuditEntityId => TenantId;
}
