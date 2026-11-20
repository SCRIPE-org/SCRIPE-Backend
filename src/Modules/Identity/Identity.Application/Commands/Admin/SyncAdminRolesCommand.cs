using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Command payload record used to execute state changes for synchronizing administrator role assignments.
/// </summary>
public sealed record SyncAdminRolesCommand(
    string AdminId,
    IReadOnlyList<RoleAssignmentDto> Assignments,
    string? ScopeTenantId = null
) : ICommand<bool>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when administrator roles are synchronized.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Admin:", "Roles:", "Permissions:", "AuthorizedNavigation:"];
}
