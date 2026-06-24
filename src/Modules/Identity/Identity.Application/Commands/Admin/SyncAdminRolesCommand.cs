using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Represents a role assignment with tenant scope.
/// </summary>
public sealed record RoleAssignmentDto(
    string RoleId,
    string? TenantId = null,
    bool InheritToChildren = true
);

/// <summary>
/// Command to sync admin roles.
/// </summary>
public sealed record SyncAdminRolesCommand(
    string AdminId,
    IReadOnlyList<RoleAssignmentDto> Assignments,
    string? ScopeTenantId = null
) : ICommand<bool>;
