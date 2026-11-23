using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for manually completing an admin's account setup (by super admin).
/// </summary>
public sealed record ManualSetupRequest(
    [Required] string NewPassword,
    [Required] string ConfirmPassword,
    bool MustChangePassword
);
