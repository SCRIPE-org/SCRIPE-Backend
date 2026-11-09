using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies 2FA during login flow for Users. Returns JWT token if successful.
/// </summary>
public sealed record VerifyUser2FACommand(string Username, string Password, string Code)
    : ICommand<TokenResponse>,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
