namespace Identity.Application.DTOs.Auth;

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
