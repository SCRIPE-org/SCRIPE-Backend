using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Permission;

/// <summary>
/// Request DTO for creating a permission
/// </summary>
public sealed record CreatePermissionRequest(
    [Required] [MaxLength(100)] string Resource,
    [Required] [MaxLength(50)] string Action,
    [MaxLength(50)] string DefaultScope = "own_site",
    [MaxLength(500)] string? Description = null,
    [MaxLength(100)] string? Category = null,
    int DisplayOrder = 0
);
