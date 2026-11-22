namespace API.Controllers;

/// <summary>
/// Request to send a password reset OTP email or magic link to an admin.
/// </summary>
public sealed record AdminPasswordResetRequest(
    string Email,
    string? TenantId = null,
    string? Method = "otp"
);
