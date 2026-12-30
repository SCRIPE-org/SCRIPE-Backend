namespace API.Controllers;

/// <summary>
/// Request to send a password reset OTP email or magic link to a user.
/// </summary>
public sealed record UserPasswordResetRequest(
    string Email,
    string? TenantId = null,
    string? Method = "otp"
);
