using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Disables 2FA for User. Requires password for confirmation.
/// </summary>
public sealed record DisableUser2FACommand(Guid UserId, string Password)
    : ICommand<bool>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when user 2FA is disabled.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "User:"];
}
