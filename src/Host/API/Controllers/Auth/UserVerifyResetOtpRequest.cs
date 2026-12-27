namespace API.Controllers;

/// <summary>
/// Request to verify an OTP code or magic-link reset token during user password reset.
/// </summary>
public sealed record UserVerifyResetOtpRequest(string Email, string Code, string? Method = null);
