using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request DTO for creating a new role
/// </summary>
public sealed record CreateRoleRequest(
    [Required] [MaxLength(100)] string Name,
    [Required] [MaxLength(50)] string Code,
    [MaxLength(500)] string? Description,
    string? TenantId,
    int Priority = 0
);
