using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request to reset password using OTP code.
/// </summary>
public sealed record ResetPasswordWithOtpRequest(
    [Required] [EmailAddress] string Email,
    [Required] [StringLength(10, MinimumLength = 4)] string Code,
    [Required] [MinLength(6)] string NewPassword
);
