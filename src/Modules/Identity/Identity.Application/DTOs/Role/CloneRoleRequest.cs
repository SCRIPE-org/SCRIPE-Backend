using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request DTO for cloning a role.
/// </summary>
public sealed record CloneRoleRequest(
    [Required] [MaxLength(100)] string NameEn,
    [Required] [MaxLength(100)] string NameAr,
    [MaxLength(500)] string? DescriptionEn,
    [MaxLength(500)] string? DescriptionAr
);
