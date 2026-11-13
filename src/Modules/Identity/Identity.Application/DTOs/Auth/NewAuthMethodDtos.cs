namespace Identity.Application.DTOs.Auth;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Passkey / WebAuthn DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// W3C WebAuthn Relying Party entity.
/// </summary>
public sealed record PasskeyRpEntity(string Name, string? Id = null);

/// <summary>
/// W3C WebAuthn User entity.
/// </summary>
public sealed record PasskeyUserEntity(string Id, string Name, string DisplayName);

/// <summary>
/// Options sent to the browser for WebAuthn registration ceremony (navigator.credentials.create).
/// Serialized as-is to match the Web Authentication API shape.
/// </summary>
public sealed record PasskeyRegistrationOptions(
    string Challenge, // base64url
    string RpId,
    string RpName,
    string UserId, // base64url of admin ID
    string UserName,
    string UserDisplayName,
    IReadOnlyList<PublicKeyCredentialParam> PubKeyCredParams,
    IReadOnlyList<ExcludeCredential>? ExcludeCredentials,
    int Timeout,
    string Attestation,
    AuthenticatorSelection AuthenticatorSelection,
    PasskeyRpEntity? Rp = null,
    PasskeyUserEntity? User = null
);

/// <summary>
/// Options sent to the browser for WebAuthn authentication ceremony (navigator.credentials.get).
/// </summary>
public sealed record PasskeyAuthenticationOptions(
    string Challenge, // base64url
    string RpId,
    int Timeout,
    IReadOnlyList<AllowCredential>? AllowCredentials,
    string UserVerification
);

/// <summary>Credential type + algorithm pair</summary>
/// <summary>
/// Represents the PublicKeyCredentialParam type.
/// </summary>
public sealed record PublicKeyCredentialParam(string Type, int Alg);

/// <summary>Credential to exclude during registration (already registered)</summary>
/// <summary>
/// Represents the ExcludeCredential type.
/// </summary>
public sealed record ExcludeCredential(string Id, string Type, IReadOnlyList<string>? Transports);

/// <summary>Credential allowed during authentication</summary>
/// <summary>
/// Represents the AllowCredential type.
/// </summary>
public sealed record AllowCredential(string Id, string Type, IReadOnlyList<string>? Transports);

/// <summary>Authenticator selection criteria for registration</summary>
/// <summary>
/// Represents the AuthenticatorSelection type.
/// </summary>
public sealed record AuthenticatorSelection(
    string ResidentKey,
    string UserVerification,
    string? AuthenticatorAttachment
);

/// <summary>Result of passkey registration</summary>
/// <summary>
/// Represents the PasskeyRegistrationResult type.
/// </summary>
public sealed record PasskeyRegistrationResult(
    string PasskeyId, // Encrypted
    string DeviceName,
    string CredentialIdMasked,
    DateTime CreatedAt
);

/// <summary>Passkey info for management UI</summary>
/// <summary>
/// Represents the PasskeyListResponse type.
/// </summary>
public sealed record PasskeyListResponse(
    string Id, // Encrypted
    string DeviceName,
    string CredentialIdMasked, // First 8 chars + "..."
    DateTime CreatedAt,
    DateTime? LastUsedAt,
    string? Transports,
    bool IsDiscoverable,
    string? Aaguid = null,
    string? ModelName = null
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Passkey Request DTOs (controller body deserialization)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Request body for POST /passkeys/registration/begin</summary>
/// <summary>
/// Represents the BeginPasskeyRegistrationRequest type.
/// </summary>
public sealed record BeginPasskeyRegistrationRequest(string? DeviceName = null);

/// <summary>Request body for POST /passkeys/registration/complete</summary>
/// <summary>
/// Represents the CompletePasskeyRegistrationRequest type.
/// </summary>
public sealed record CompletePasskeyRegistrationRequest(
    string AttestationObjectBase64,
    string ClientDataJsonBase64,
    string DeviceName,
    string? Transports,
    object? ClientExtensionResults = null
);

/// <summary>Request body for POST /passkeys/authentication/begin</summary>
/// <summary>
/// Represents the BeginPasskeyAuthenticationRequest type.
/// </summary>
public sealed record BeginPasskeyAuthenticationRequest(string? Identifier, string? TenantId);

/// <summary>Request body for POST /passkeys/authentication/verify</summary>
/// <summary>
/// Represents the VerifyPasskeyAuthenticationRequest type.
/// </summary>
public sealed record VerifyPasskeyAuthenticationRequest(
    string CredentialIdBase64,
    string AuthenticatorDataBase64,
    string ClientDataJsonBase64,
    string SignatureBase64,
    string? UserHandleBase64,
    string? TenantId,
    string? DeviceInfo,
    object? ClientExtensionResults = null
);

/// <summary>Request body for POST /auth/passkeys/sudo-verify</summary>
public sealed record BiometricSudoVerifyRequest(
    string CredentialIdBase64,
    string AuthenticatorDataBase64,
    string ClientDataJsonBase64,
    string SignatureBase64,
    object? ClientExtensionResults = null
);

/// <summary>Response for POST /auth/passkeys/sudo-verify</summary>
public sealed record SudoVerifyResult(
    string SudoToken,
    DateTime ExpiresAt,
    bool Verified = true,
    int ExpiresInSeconds = 300
);

/// <summary>Request body for PATCH /passkeys/{id}/name</summary>
/// <summary>
/// Represents the RenamePasskeyRequest type.
/// </summary>
public sealed record RenamePasskeyRequest(string NewName);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// QR Login DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Response for QR session creation</summary>
/// <summary>
/// Represents the QrSessionCreatedResponse type.
/// </summary>
public sealed record QrSessionCreatedResponse(
    /// <summary>Encrypted session ID (for polling)</summary>
    string SessionId,
    /// <summary>Session token to encode in the QR code</summary>
    string SessionToken,
    /// <summary>Deep link URL to embed in QR: scripe://qr-login?token={token}</summary>
    string QrUrl,
    DateTime ExpiresAt
);

/// <summary>Response for QR session status polling</summary>
/// <summary>
/// Represents the QrSessionStatusResponse type.
/// </summary>
public sealed record QrSessionStatusResponse(
    /// <summary>"pending", "scanned", "approved", "expired", "rejected", "consumed"</summary>
    string Status,
    /// <summary>JWT — only present when status = "approved" (one-time delivery)</summary>
    string? AccessToken,
    /// <summary>Token expiry — only present when status = "approved"</summary>
    DateTime? ExpiresAt,
    /// <summary>Display name of the admin who approved (UX feedback)</summary>
    string? ApproverName,
    /// <summary>Profile of logged-in admin (avoids extra getCurrentPrincipal round-trip)</summary>
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile,
    /// <summary>Redirect path after login</summary>
    string? DefaultRedirectPath
);

/// <summary>Confirmation shown to approver before they approve/reject</summary>
/// <summary>
/// Represents the QrApprovalConfirmation type.
/// </summary>
public sealed record QrApprovalConfirmation(
    string SessionId,
    string InitiatorIp,
    string? InitiatorBrowser,
    string? InitiatorOs,
    DateTime SessionCreatedAt
);

/// <summary>Request body for POST /qr-login/session</summary>
/// <summary>
/// Represents the CreateQrSessionRequest type.
/// </summary>
public sealed record CreateQrSessionRequest(string? TenantId);

/// <summary>Request body for POST /qr-login/approve</summary>
/// <summary>
/// Represents the ApproveQrSessionRequest type.
/// </summary>
public sealed record ApproveQrSessionRequest(string SessionToken, string? DeviceInfo);

/// <summary>Request body for POST /qr-login/reject</summary>
/// <summary>
/// Represents the RejectQrSessionRequest type.
/// </summary>
public sealed record RejectQrSessionRequest(string SessionToken);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Phone OTP Login DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Request body for POST /phone-otp/request</summary>
/// <summary>
/// Represents the RequestPhoneOtpLoginRequest type.
/// </summary>
public sealed record RequestPhoneOtpLoginRequest(string Identifier, string? TenantId);

/// <summary>Response for phone OTP request (includes masked phone for UX)</summary>
/// <summary>
/// Represents the PhoneOtpRequestResponse type.
/// </summary>
public sealed record PhoneOtpRequestResponse(
    bool Sent,
    /// <summary>Masked phone number: "••••1234"</summary>
    string? MaskedPhone,
    int? RetryAfterSeconds,
    string? Error
);

/// <summary>Request body for POST /phone-otp/verify</summary>
/// <summary>
/// Represents the VerifyPhoneOtpLoginRequest type.
/// </summary>
public sealed record VerifyPhoneOtpLoginRequest(
    string Identifier,
    string Code,
    string? TenantId,
    string? DeviceInfo
);
