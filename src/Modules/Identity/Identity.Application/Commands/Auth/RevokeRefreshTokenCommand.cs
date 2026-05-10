using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to revoke/invalidate a refresh token (logout)
/// </summary>
public sealed record RevokeRefreshTokenCommand(string RefreshToken) : ICommand;
