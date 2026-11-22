namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Discriminated challenge payload for elevating the current authenticated session into Sudo mode.
/// </summary>
public sealed record VerifySudoRequest(
    string Method,
    string? Password = null,
    string? TotpCode = null,
    VerifyPasskeyAuthenticationRequest? PasskeyAssertion = null
);
