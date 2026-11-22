namespace Identity.Application.DTOs.Auth;

/// <summary>Authenticator selection criteria for registration</summary>
public sealed record AuthenticatorSelection(
    string ResidentKey,
    string UserVerification,
    string? AuthenticatorAttachment
);
