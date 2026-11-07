using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Verify passkey authentication — validates the assertion response,
/// performs all standard login checks, and issues JWT tokens.
/// If the account has TOTP 2FA enabled, no session is issued yet — the response carries
/// Requires2FA instead, same as password/phone-OTP login (SF-2).
/// </summary>
public sealed record VerifyPasskeyAuthenticationCommand(
    string CredentialIdBase64,
    string AuthenticatorDataBase64,
    string ClientDataJsonBase64,
    string SignatureBase64,
    /// <summary>For discoverable credentials (resident keys)</summary>
    string? UserHandleBase64,
    string? TenantId,
    string? DeviceInfo,
    string? IpAddress,
    object? ClientExtensionResults = null
) : ICommand<TokenResponse>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
