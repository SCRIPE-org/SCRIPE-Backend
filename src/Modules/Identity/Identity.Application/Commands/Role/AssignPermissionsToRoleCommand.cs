using Core.Application.Caching;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Role;
using Core.Application.Common;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Assign permissions to a role — invalidates role and permission cache
/// </summary>
public sealed record AssignPermissionsToRoleCommand(
    string RoleId,
    IReadOnlyList<PermissionAssignment> Permissions
) : IRequest<Result<bool>>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Roles:", "Permissions:"];
}
