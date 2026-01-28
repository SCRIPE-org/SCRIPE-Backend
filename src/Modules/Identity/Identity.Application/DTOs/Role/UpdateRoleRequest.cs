using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request DTO for updating a role
/// </summary>
public sealed record UpdateRoleRequest(
    [Required] [MaxLength(100)] string Name,
    [MaxLength(500)] string? Description,
    int Priority
);
