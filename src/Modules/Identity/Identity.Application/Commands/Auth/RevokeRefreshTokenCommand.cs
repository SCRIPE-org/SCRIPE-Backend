using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to revoke/invalidate a refresh token (logout)
/// </summary>
public sealed record RevokeRefreshTokenCommand(string RefreshToken) : IRequest<Result>;
