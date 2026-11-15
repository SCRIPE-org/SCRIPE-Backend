using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Add members (admins) to a user group.
/// </summary>
public sealed record AddMembersToGroupCommand(string GroupId, IReadOnlyList<string> AdminIds)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when group members are added.</summary>
    public string[] CachePrefixesToInvalidate => ["UserGroup:", "Admin:", "AuthorizedNavigation:"];
}
