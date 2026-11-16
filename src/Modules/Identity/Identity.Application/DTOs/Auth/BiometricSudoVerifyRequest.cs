namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /auth/passkeys/sudo-verify</summary>
public sealed record BiometricSudoVerifyRequest(
    string CredentialIdBase64,
    string AuthenticatorDataBase64,
    string ClientDataJsonBase64,
    string SignatureBase64,
    object? ClientExtensionResults = null,
    string? ChallengeToken = null,
    string? UserHandleBase64 = null
);
