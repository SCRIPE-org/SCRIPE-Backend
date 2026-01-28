using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request DTO for creating a tenant
/// </summary>
public sealed record CreateTenantRequest(
    [Required] [MaxLength(200)] string Name,
    [Required] [MaxLength(50)] string Code,
    string? ParentTenantId,
    [MaxLength(500)] string? Description,
    [MaxLength(500)] string? Address
);
