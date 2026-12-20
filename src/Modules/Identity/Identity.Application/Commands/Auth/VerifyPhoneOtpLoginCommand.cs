using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verify a phone OTP and issue JWT tokens on success.
/// Performs all standard login checks (active, activated, lockout, tenant status).
/// </summary>
/// <param name="Identifier">Email, username or phone number.</param>
/// <param name="Code">6-digit SMS code.</param>
/// <param name="TenantId">Optional ENCRYPTED tenant id of the chosen workspace; empty = platform / discovery.</param>
/// <param name="DeviceInfo">Optional client device metadata stored on the refresh token.</param>
/// <param name="IpAddress">Client IP (set by the controller).</param>
/// <param name="StaySignedIn">Whether to issue a long-lived (7 day) persistent refresh token; carried through the 2FA pending ticket.</param>
/// <param name="IsPlatformAdmin">When true (and <paramref name="TenantId"/> is empty), explicitly targets the platform workspace from a multi-workspace picker.</param>
public sealed record VerifyPhoneOtpLoginCommand(
    string Identifier,
    string Code,
    string? TenantId,
    string? DeviceInfo,
    string? IpAddress,
    bool StaySignedIn = false,
    bool IsPlatformAdmin = false
)
    : ICommand<TokenResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when phone OTP authentication completes.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AuthorizedNavigation:"];
}
