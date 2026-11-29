using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Confirms 2FA setup by verifying the code from the authenticator app.
/// </summary>
public sealed record ConfirmUser2FACommand(Guid UserId, string Code)
    : ICommand<bool>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when user 2FA is confirmed.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "User:"];
}
