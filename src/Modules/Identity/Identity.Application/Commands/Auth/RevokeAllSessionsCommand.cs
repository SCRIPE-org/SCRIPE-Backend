using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Revoke all sessions for an admin except the current one.
/// Returns the number of sessions revoked.
/// </summary>
public sealed record RevokeAllSessionsCommand(Guid AdminId, string? CurrentRefreshToken)
    : ICommand<int>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when all other admin sessions are revoked.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:"];
}
