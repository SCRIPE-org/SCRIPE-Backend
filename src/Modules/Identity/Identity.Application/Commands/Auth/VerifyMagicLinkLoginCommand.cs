using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies a magic-link login token and issues JWT tokens on success.
/// The raw token arrives from the URL; only its SHA256 hash is compared.
/// </summary>
public sealed record VerifyMagicLinkLoginCommand(
    string Token,
    string? TenantId = null,
    string? DeviceInfo = null,
    string? IpAddress = null
) : ICommand<TokenResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
