using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Assign permissions to a role
/// </summary>
public sealed record AssignPermissionsToRoleCommand(
    string RoleId,
    IReadOnlyList<PermissionAssignment> Permissions
) : ICommand<bool>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.PermissionGranted;
    public string AuditEntityType => "Role";
    public string? AuditEntityId => RoleId;
}
