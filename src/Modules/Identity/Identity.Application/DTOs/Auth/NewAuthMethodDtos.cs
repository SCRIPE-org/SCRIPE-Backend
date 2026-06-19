namespace Identity.Application.DTOs.Auth;

// ═══════════════════════════════════════════════════════════════════════════
// Passkey / WebAuthn DTOs
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>
/// Options sent to the browser for WebAuthn registration ceremony (navigator.credentials.create).
/// Serialized as-is to match the Web Authentication API shape.
/// </summary>
public sealed record PasskeyRegistrationOptions(
    string Challenge,       // base64url
    string RpId,
    string RpName,
    string UserId,          // base64url of admin ID
    string UserName,
    string UserDisplayName,
    IReadOnlyList<PublicKeyCredentialParam> PubKeyCredParams,
    IReadOnlyList<ExcludeCredential>? ExcludeCredentials,
    int Timeout,
    string Attestation,
    AuthenticatorSelection AuthenticatorSelection
);

/// <summary>
/// Options sent to the browser for WebAuthn authentication ceremony (navigator.credentials.get).
/// </summary>
public sealed record PasskeyAuthenticationOptions(
    string Challenge,       // base64url
    string RpId,
    int Timeout,
    IReadOnlyList<AllowCredential>? AllowCredentials,
    string UserVerification
);

/// <summary>Credential type + algorithm pair</summary>
public sealed record PublicKeyCredentialParam(string Type, int Alg);

/// <summary>Credential to exclude during registration (already registered)</summary>
public sealed record ExcludeCredential(string Id, string Type, IReadOnlyList<string>? Transports);

/// <summary>Credential allowed during authentication</summary>
public sealed record AllowCredential(string Id, string Type, IReadOnlyList<string>? Transports);

/// <summary>Authenticator selection criteria for registration</summary>
public sealed record AuthenticatorSelection(
    string ResidentKey,
    string UserVerification,
    string? AuthenticatorAttachment
);

/// <summary>Result of passkey registration</summary>
public sealed record PasskeyRegistrationResult(
    string PasskeyId,       // Encrypted
    string DeviceName,
    string CredentialIdMasked,
    DateTime CreatedAt
);

/// <summary>Passkey info for management UI</summary>
public sealed record PasskeyListResponse(
    string Id,              // Encrypted
    string DeviceName,
    string CredentialIdMasked,  // First 8 chars + "..."
    DateTime CreatedAt,
    DateTime? LastUsedAt,
    string? Transports,
    bool IsDiscoverable
);

// ═══════════════════════════════════════════════════════════════════════════
// Passkey Request DTOs (controller body deserialization)
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Request body for POST /passkeys/registration/begin</summary>
public sealed record BeginPasskeyRegistrationRequest(string? DeviceName = null);

/// <summary>Request body for POST /passkeys/registration/complete</summary>
public sealed record CompletePasskeyRegistrationRequest(
    string AttestationObjectBase64,
    string ClientDataJsonBase64,
    string DeviceName,
    string? Transports
);

/// <summary>Request body for POST /passkeys/authentication/begin</summary>
public sealed record BeginPasskeyAuthenticationRequest(
    string? Identifier,
    string? TenantId
);

/// <summary>Request body for POST /passkeys/authentication/verify</summary>
public sealed record VerifyPasskeyAuthenticationRequest(
    string CredentialIdBase64,
    string AuthenticatorDataBase64,
    string ClientDataJsonBase64,
    string SignatureBase64,
    string? UserHandleBase64,
    string? TenantId,
    string? DeviceInfo
);

/// <summary>Request body for PATCH /passkeys/{id}/name</summary>
public sealed record RenamePasskeyRequest(string NewName);

// ═══════════════════════════════════════════════════════════════════════════
// QR Login DTOs
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Response for QR session creation</summary>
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
public sealed record QrSessionStatusResponse(
    /// <summary>"pending", "scanned", "approved", "expired", "rejected", "consumed"</summary>
    string Status,
    /// <summary>JWT — only present when status = "approved" (one-time delivery)</summary>
    string? AccessToken,
    /// <summary>Token expiry — only present when status = "approved"</summary>
    DateTime? ExpiresAt,
    /// <summary>Display name of the admin who approved (UX feedback)</summary>
    string? ApproverName,
    /// <summary>Profile of logged-in admin (avoids extra getMe round-trip)</summary>
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile,
    /// <summary>Redirect path after login</summary>
    string? DefaultRedirectPath
);

/// <summary>Confirmation shown to approver before they approve/reject</summary>
public sealed record QrApprovalConfirmation(
    string SessionId,
    string InitiatorIp,
    string? InitiatorBrowser,
    string? InitiatorOs,
    DateTime SessionCreatedAt
);

/// <summary>Request body for POST /qr-login/session</summary>
public sealed record CreateQrSessionRequest(string? TenantId);

/// <summary>Request body for POST /qr-login/approve</summary>
public sealed record ApproveQrSessionRequest(
    string SessionToken,
    string? DeviceInfo
);

/// <summary>Request body for POST /qr-login/reject</summary>
public sealed record RejectQrSessionRequest(string SessionToken);

// ═══════════════════════════════════════════════════════════════════════════
// Phone OTP Login DTOs
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Request body for POST /phone-otp/request</summary>
public sealed record RequestPhoneOtpLoginRequest(
    string Identifier,
    string? TenantId
);

/// <summary>Response for phone OTP request (includes masked phone for UX)</summary>
public sealed record PhoneOtpRequestResponse(
    bool Sent,
    /// <summary>Masked phone number: "••••1234"</summary>
    string? MaskedPhone,
    int? RetryAfterSeconds,
    string? Error
);

/// <summary>Request body for POST /phone-otp/verify</summary>
public sealed record VerifyPhoneOtpLoginRequest(
    string Identifier,
    string Code,
    string? TenantId,
    string? DeviceInfo
);
