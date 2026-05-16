using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Refresh token command
/// </summary>
public sealed record RefreshTokenCommand(
    string RefreshToken,
    string? DeviceInfo,
    string? IpAddress
) : IRequest<Result<TokenResponse>>;
