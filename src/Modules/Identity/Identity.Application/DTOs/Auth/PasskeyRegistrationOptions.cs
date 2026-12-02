namespace Identity.Application.DTOs.Auth;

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
    PasskeyUserEntity? User = null,
    string? ChallengeToken = null,
    string? Mode = null
);
