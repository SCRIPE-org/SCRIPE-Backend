namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to verify 2FA during login.
/// Password flow: <c>Identifier</c> + <c>Password</c>. Passwordless flow (SSO, SAML, magic link, phone OTP):
/// <c>TwoFactorPendingToken</c> only (mutually exclusive with <c>Password</c>; the account comes from the server-side ticket).
/// </summary>
public sealed record Verify2FARequest(
    string? Identifier,
    string? Password,
    string Code,
    string? TenantId = null,
    string? TwoFactorPendingToken = null,
    bool StaySignedIn = false,
    string? ReturnOrigin = null,
    string? ReturnPath = null
);
