using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for revoke refresh token command.
/// Contains fields such as RefreshToken.
/// </summary>
public sealed record RevokeRefreshTokenCommand(string RefreshToken) : ICommand;
