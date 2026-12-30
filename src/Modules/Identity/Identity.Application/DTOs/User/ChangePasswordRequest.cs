using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.User;

/// <summary>
/// Request DTO for changing own password
/// </summary>
public sealed record ChangePasswordRequest(
    string? CurrentPassword,
    [Required] string NewPassword,
    string? TwoFactorCode = null,
    string? RefreshToken = null
);
