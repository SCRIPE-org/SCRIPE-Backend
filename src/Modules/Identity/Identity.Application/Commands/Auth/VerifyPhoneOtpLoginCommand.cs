using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verify a phone OTP and issue JWT tokens on success.
/// Performs all standard login checks (active, activated, lockout, tenant status).
/// </summary>
public sealed record VerifyPhoneOtpLoginCommand(
    string Identifier,
    string Code,
    string? TenantId,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<TokenResponse>, IInvalidatesCache, IIdempotentCommand, IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when phone OTP authentication completes.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AuthorizedNavigation:"];
}
