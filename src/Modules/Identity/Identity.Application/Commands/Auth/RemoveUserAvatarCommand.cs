using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Remove user profile avatar.
/// </summary>
public sealed record RemoveUserAvatarCommand(Guid UserId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an operator avatar is removed.</summary>
    public string[] CachePrefixesToInvalidate => ["UserAvatar:", "AccountDossier:", "User:"];
}
