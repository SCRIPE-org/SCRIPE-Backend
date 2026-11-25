using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request DTO for creating a new role
/// </summary>
public sealed record CreateRoleRequest(
    [Required] [MaxLength(100)] string NameEn,
    [Required] [MaxLength(100)] string NameAr,
    [Required] [MaxLength(50)] string Code,
    [MaxLength(500)] string? DescriptionEn,
    [MaxLength(500)] string? DescriptionAr,
    string? TenantId,
    int Priority = 0,
    [MaxLength(128)] string? DefaultLandingTarget = null,
    bool IsLandingEnforced = false,
    IReadOnlyList<string>? PermissionIds = null,
    IReadOnlyList<PermissionAssignment>? Permissions = null
);
