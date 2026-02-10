using Core.Application.Abstractions;
using Core.Application.Messaging;
using Core.Domain.Entities;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Represents a role assignment with tenant scope.
/// </summary>
public record RoleAssignmentDto(
    string RoleId,
    string? TenantId = null,
    bool InheritToChildren = true
);

public record SyncAdminRolesCommand(
    string AdminId,
    IReadOnlyList<RoleAssignmentDto> Assignments,
    string? ScopeTenantId = null
) : ICommand<bool>, IAuditedCommand
{
    public string AuditEventType => AuditEventTypes.Update;
    public string AuditEntityType => "AdminRole";
    public string? AuditEntityId => AdminId;
}
