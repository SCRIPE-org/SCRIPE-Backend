namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to confirm 2FA setup
/// </summary>
public sealed record Confirm2FARequest(string Code);
