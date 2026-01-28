using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Permission;

/// <summary>
/// Request DTO for updating a permission
/// </summary>
public sealed record UpdatePermissionRequest(
    [MaxLength(500)] string? Description,
    [MaxLength(100)] string? Category,
    [MaxLength(50)] string DefaultScope,
    int DisplayOrder
);
