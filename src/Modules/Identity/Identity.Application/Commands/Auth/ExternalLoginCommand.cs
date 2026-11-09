using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command for external OAuth provider login.
/// </summary>
public sealed record ExternalLoginCommand(
    string Provider,
    string Token,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<TokenResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
