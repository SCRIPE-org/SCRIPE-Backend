using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Remove a member (user) from a user group.
/// </summary>
public sealed record RemoveMemberFromGroupCommand(string GroupId, string UserId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a group member is removed.</summary>
    public string[] CachePrefixesToInvalidate => ["UserGroup:", "User:", "AuthorizedNavigation:"];
}
