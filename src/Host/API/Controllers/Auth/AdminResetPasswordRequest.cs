namespace API.Controllers;

/// <summary>
/// Request to reset admin password using OTP code.
/// TenantIds (encrypted): null/empty resets all workspaces; populated resets selected workspaces only.
/// </summary>
public sealed record AdminResetPasswordRequest(
    string Email,
    string? Code,
    string NewPassword,
    string[]? TenantIds = null,
    string? Otp = null,
    string? Method = null,
    string? ResetGrantToken = null
);
