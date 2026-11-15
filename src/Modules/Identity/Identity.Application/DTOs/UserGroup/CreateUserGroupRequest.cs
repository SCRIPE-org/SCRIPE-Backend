using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Request DTO for creating a new user group.
/// </summary>
public sealed record CreateUserGroupRequest(
    [Required] [MaxLength(100)] string NameEn,
    [Required] [MaxLength(100)] string NameAr,
    [Required] [MaxLength(50)] string Code,
    [MaxLength(500)] string? DescriptionEn,
    [MaxLength(500)] string? DescriptionAr,
    [Required] [MinLength(1)] IReadOnlyList<string> RoleIds,
    string? TenantId
);
