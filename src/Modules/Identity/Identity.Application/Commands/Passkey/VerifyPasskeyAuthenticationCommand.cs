using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Verify passkey authentication — validates the assertion response,
/// performs all standard login checks, and issues JWT tokens.
/// If the account has TOTP 2FA enabled, no session is issued yet — the response carries
/// Requires2FA instead, same as password/phone-OTP login (SF-2).
/// </summary>
/// <param name="CredentialIdBase64">Base64-encoded WebAuthn credential identifier.</param>
/// <param name="AuthenticatorDataBase64">Base64-encoded authenticator assertion data.</param>
/// <param name="ClientDataJsonBase64">Base64-encoded clientDataJSON payload.</param>
/// <param name="SignatureBase64">Base64-encoded WebAuthn assertion signature.</param>
/// <param name="UserHandleBase64">Optional user handle for discoverable credentials (resident keys).</param>
/// <param name="TenantId">Optional encrypted tenant identifier.</param>
/// <param name="DeviceInfo">Optional client device metadata.</param>
/// <param name="IpAddress">Optional client IP address.</param>
/// <param name="ClientExtensionResults">Optional WebAuthn client extension outputs.</param>
public sealed record VerifyPasskeyAuthenticationCommand(
    string CredentialIdBase64,
    string AuthenticatorDataBase64,
    string ClientDataJsonBase64,
    string SignatureBase64,
    string? UserHandleBase64,
    string? TenantId,
    string? DeviceInfo,
    string? IpAddress,
    object? ClientExtensionResults = null,
    string? ChallengeToken = null,
    bool StaySignedIn = false
) : ICommand<TokenResponse>, IInvalidatesCache, IIdempotentCommand,
    IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when passkey authentication succeeds.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Passkeys:", "Auth:", "Admin:", "AuthorizedNavigation:"];
}
