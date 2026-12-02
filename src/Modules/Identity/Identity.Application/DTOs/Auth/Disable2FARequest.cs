namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to disable 2FA
/// </summary>
public sealed record Disable2FARequest(string? Password = null, string? TwoFactorCode = null);
