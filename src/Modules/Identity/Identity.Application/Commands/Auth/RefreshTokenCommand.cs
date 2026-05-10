using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Refresh token command
/// </summary>
public sealed record RefreshTokenCommand(
    string RefreshToken,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<TokenResponse>;
