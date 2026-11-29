using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Revoke all sessions for an admin except the current one.
/// Requires cryptographic session-bound Sudo step-up verification.
/// Returns the number of sessions revoked.
/// </summary>
public sealed record RevokeAllSessionsCommand(Guid AdminId, string? CurrentRefreshToken)
    : ICommand<int>,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string? StepUpToken => null;

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the cache key prefixes invalidated when all other admin sessions are revoked.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:"];
}
