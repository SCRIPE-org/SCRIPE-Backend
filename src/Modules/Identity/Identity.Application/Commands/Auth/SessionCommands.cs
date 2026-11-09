using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Revoke a single session by token ID.
/// </summary>
public sealed record RevokeSessionCommand(Guid AdminId, string TokenId)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Revoke all sessions for an admin except the current one.
/// Returns the number of sessions revoked.
/// </summary>
public sealed record RevokeAllSessionsCommand(Guid AdminId, string? CurrentRefreshToken)
    : ICommand<int>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
