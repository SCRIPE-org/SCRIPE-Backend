using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for changing own password
/// </summary>
public sealed record ChangePasswordRequest(
    [Required] [MinLength(6)] string CurrentPassword,
    [Required] [MinLength(6)] string NewPassword,
    string? TwoFactorCode = null
);
