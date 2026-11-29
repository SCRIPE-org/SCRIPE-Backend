namespace Identity.Application.DTOs.Auth;

/// <summary>Result of passkey registration</summary>
public sealed record PasskeyRegistrationResult(
    string PasskeyId, // Encrypted
    string DeviceName,
    string CredentialIdMasked,
    DateTime CreatedAt
);
