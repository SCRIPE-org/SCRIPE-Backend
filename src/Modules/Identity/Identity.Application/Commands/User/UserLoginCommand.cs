using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.User;

/// <summary>
/// User login command
/// </summary>
public sealed record UserLoginCommand(
    string Username,
    string Password,
    string? DeviceInfo,
    string? IpAddress,
    bool StaySignedIn = false
) : ICommand<TokenResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
