using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Revoke a single session by token ID.
/// </summary>
public record RevokeSessionCommand(Guid AdminId, string TokenId) : IRequest<Result>;

/// <summary>
/// Revoke all sessions for an admin except the current one.
/// Returns the number of sessions revoked.
/// </summary>
public record RevokeAllSessionsCommand(
    Guid AdminId,
    string? CurrentRefreshToken
) : IRequest<Result<int>>;
