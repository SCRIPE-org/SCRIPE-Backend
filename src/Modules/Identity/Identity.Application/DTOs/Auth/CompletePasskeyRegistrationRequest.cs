using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /passkeys/registration/complete</summary>
public sealed record CompletePasskeyRegistrationRequest(
    string AttestationObjectBase64,
    string ClientDataJsonBase64,
    [property: Required, MaxLength(200)] string DeviceName,
    IReadOnlyList<string>? Transports = null,
    object? ClientExtensionResults = null,
    string? ChallengeToken = null,
    string? AttestationMode = null,
    string? CredentialIdBase64 = null
);
