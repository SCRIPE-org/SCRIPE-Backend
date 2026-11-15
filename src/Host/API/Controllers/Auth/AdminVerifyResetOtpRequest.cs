namespace API.Controllers;

/// <summary>
/// Request to verify OTP code during admin password reset.
/// </summary>
public sealed record AdminVerifyResetOtpRequest(string Email, string Code);
