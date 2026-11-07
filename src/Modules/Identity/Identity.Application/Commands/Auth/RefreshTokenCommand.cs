using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Refresh token command
/// </summary>
public sealed record RefreshTokenCommand(
    string RefreshToken,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<TokenResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
