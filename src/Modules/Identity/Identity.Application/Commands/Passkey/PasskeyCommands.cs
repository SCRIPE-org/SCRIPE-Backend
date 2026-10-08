using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Registration Ceremony
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Begin passkey registration â€” generates a challenge and returns
/// PublicKeyCredentialCreationOptions for navigator.credentials.create().
/// Requires authenticated admin (existing JWT).
/// </summary>
public sealed record BeginPasskeyRegistrationCommand(string? DeviceName = null)
    : ICommand<PasskeyRegistrationOptions>;

/// <summary>
/// Complete passkey registration â€” verifies the attestation response
/// and stores the credential (public key + metadata).
/// </summary>
public sealed record CompletePasskeyRegistrationCommand(
    string AttestationObjectBase64,
    string ClientDataJsonBase64,
    string DeviceName,
    string? Transports
) : ICommand<PasskeyRegistrationResult>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Authentication Ceremony
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Begin passkey authentication â€” generates a challenge and returns
/// PublicKeyCredentialRequestOptions for navigator.credentials.get().
/// No auth required (this IS the login endpoint).
/// </summary>
public sealed record BeginPasskeyAuthenticationCommand(
    /// <summary>Optional: email/username for non-discoverable flow</summary>
    string? Identifier,
    /// <summary>Optional: tenant-scoped login</summary>
    string? TenantId
) : ICommand<PasskeyAuthenticationOptions>;

/// <summary>
/// Verify passkey authentication â€” validates the assertion response,
/// performs all standard login checks, and issues JWT tokens.
/// If the account has TOTP 2FA enabled, no session is issued yet â€” the response carries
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
    string? IpAddress
) : ICommand<TokenResponse>;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Passkey Management
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>List all passkeys for the authenticated admin</summary>
/// <summary>
/// Represents the ListPasskeysQuery type.
/// </summary>
public sealed record ListPasskeysQuery()
    : IQuery<List<PasskeyListResponse>>;

/// <summary>
/// Remove a passkey. Requires step-up authentication (recent JWT or 2FA).
/// </summary>
public sealed record RemovePasskeyCommand(Guid PasskeyId) : ICommand;

/// <summary>Rename a passkey (update the friendly device name)</summary>
/// <summary>
/// Represents the RenamePasskeyCommand type.
/// </summary>
public sealed record RenamePasskeyCommand(Guid PasskeyId, string NewName) : ICommand;
