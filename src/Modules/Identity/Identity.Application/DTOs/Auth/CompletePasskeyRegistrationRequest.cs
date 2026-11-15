namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /passkeys/registration/complete</summary>
public sealed record CompletePasskeyRegistrationRequest(
    string AttestationObjectBase64,
    string ClientDataJsonBase64,
    string DeviceName,
    string? Transports,
    object? ClientExtensionResults = null
);
