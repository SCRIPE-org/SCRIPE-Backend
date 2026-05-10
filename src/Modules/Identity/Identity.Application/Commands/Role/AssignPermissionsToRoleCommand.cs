using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Assign permissions to a role — invalidates role and permission cache
/// </summary>
public sealed record AssignPermissionsToRoleCommand(
    string RoleId,
    IReadOnlyList<PermissionAssignment> Permissions
) : ICommand<bool>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Roles:", "Permissions:"];
}
