using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command payload record used to unlock a locked-out user account.
/// </summary>
public sealed record UnlockUserCommand(string Id)
    : ICommand,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a user is unlocked.</summary>
    public string[] CachePrefixesToInvalidate => ["User:", "Auth:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.Users.Unlock.Enabled";
}
