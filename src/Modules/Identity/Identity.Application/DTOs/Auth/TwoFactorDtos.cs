namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to confirm 2FA setup
/// </summary>
public sealed record Confirm2FARequest(string Code);

/// <summary>
/// Request to verify 2FA during login.
/// Uses Identifier (email or username) to match the login flow.
/// </summary>
public sealed record Verify2FARequest(
    string Identifier,
    string Password,
    string Code,
    string? TenantId = null
);

/// <summary>
/// Request to disable 2FA
/// </summary>
public sealed record Disable2FARequest(string Password, string TwoFactorCode);
