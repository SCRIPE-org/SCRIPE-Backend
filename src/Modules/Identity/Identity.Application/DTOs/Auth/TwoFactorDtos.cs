namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to confirm 2FA setup
/// </summary>
public sealed record Confirm2FARequest(string Code);

/// <summary>
/// Request to verify 2FA during login
/// </summary>
public sealed record Verify2FARequest(string Username, string Password, string Code);

/// <summary>
/// Request to disable 2FA
/// </summary>
public sealed record Disable2FARequest(string Password, string TwoFactorCode);
