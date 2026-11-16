namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Options sent to the browser for WebAuthn authentication ceremony (navigator.credentials.get).
/// </summary>
public sealed record PasskeyAuthenticationOptions(
    string Challenge, // base64url
    string RpId,
    int Timeout,
    IReadOnlyList<AllowCredential>? AllowCredentials,
    string UserVerification,
    string? ChallengeToken = null
);
