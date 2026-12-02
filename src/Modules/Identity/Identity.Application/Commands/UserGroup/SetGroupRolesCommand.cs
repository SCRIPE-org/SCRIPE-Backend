using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Set roles for a user group (nuke-and-pave).
/// </summary>
public sealed record SetGroupRolesCommand(string GroupId, IReadOnlyList<string> RoleIds)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for the user group.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when group roles are replaced.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["UserGroup:", "Admin:", "AuthorizedNavigation:", "Permissions:", "Roles:"];
}
