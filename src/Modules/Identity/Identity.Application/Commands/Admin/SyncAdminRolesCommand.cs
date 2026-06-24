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
/// Command payload record used to execute state changes for sync admin roles command.
/// Contains fields such as AdminId, ScopeTenantId.
/// </summary>
public sealed record SyncAdminRolesCommand(
    string AdminId,
    IReadOnlyList<RoleAssignmentDto> Assignments,
    string? ScopeTenantId = null
) : ICommand<bool>;
