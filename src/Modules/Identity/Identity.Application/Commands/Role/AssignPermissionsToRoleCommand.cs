using Core.Application.Caching;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Role;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Assign permissions to a role — invalidates role and permission cache
/// </summary>
public sealed record AssignPermissionsToRoleCommand(
    string RoleId,
    IReadOnlyList<PermissionAssignment> Permissions
) : ICommand<bool>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Roles:", "Permissions:"];
}
