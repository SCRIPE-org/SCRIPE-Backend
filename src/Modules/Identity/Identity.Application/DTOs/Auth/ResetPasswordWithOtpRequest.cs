using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to reset password using OTP code.
/// </summary>
public sealed record ResetPasswordWithOtpRequest(
    [Required] [EmailAddress] string Email,
    [Required] string Code,
    [Required] string NewPassword,
    string? TenantId = null,
    string? TenantCode = null
);
