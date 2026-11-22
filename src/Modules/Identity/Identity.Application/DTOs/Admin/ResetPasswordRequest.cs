using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for resetting password (by super admin)
/// </summary>
public sealed record ResetPasswordRequest([Required] [MinLength(6)] string NewPassword);
