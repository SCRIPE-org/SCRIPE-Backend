using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Assign permissions to a role — invalidates role and permission cache
/// </summary>
public sealed record AssignPermissionsToRoleCommand(
    string RoleId,
    IReadOnlyList<PermissionAssignment> Permissions
) : ICommand<bool>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>
    /// Gets or sets the idempotency key for deduplicating retried requests.
    /// </summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Gets the cache key prefixes invalidated when this command completes.
    /// </summary>
    public string[] CachePrefixesToInvalidate =>
        ["Roles:", "Permissions:", "AuthorizedNavigation:"];
}
