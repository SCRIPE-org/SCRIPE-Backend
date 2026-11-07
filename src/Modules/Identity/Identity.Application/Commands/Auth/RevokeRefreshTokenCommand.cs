using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for revoke refresh token command.
/// Contains fields such as RefreshToken.
/// </summary>
[NaturallyIdempotent("Natural idempotency: HTTP DELETE/revocation of refresh token")]
public sealed record RevokeRefreshTokenCommand(string RefreshToken) : ICommand;
