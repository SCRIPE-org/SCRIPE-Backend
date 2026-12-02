namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /passkeys/authentication/verify</summary>
public sealed record VerifyPasskeyAuthenticationRequest(
    string CredentialIdBase64,
    string AuthenticatorDataBase64,
    string ClientDataJsonBase64,
    string SignatureBase64,
    string? UserHandleBase64,
    string? TenantId,
    string? DeviceInfo,
    object? ClientExtensionResults = null,
    string? ChallengeToken = null,
    bool StaySignedIn = false
);
