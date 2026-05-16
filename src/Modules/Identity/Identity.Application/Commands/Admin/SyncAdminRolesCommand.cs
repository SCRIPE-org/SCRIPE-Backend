using AstraFlow.Mediator;
using Core.Application.Common;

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
) : IRequest<Result<bool>>;
