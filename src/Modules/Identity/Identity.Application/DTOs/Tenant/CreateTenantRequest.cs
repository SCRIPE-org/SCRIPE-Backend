using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request DTO for creating a tenant
/// Accepts optional list of encrypted permission IDs to assign to the tenant
/// Auto-creates {CODE}_SUPER_ADMIN and {CODE}_DEFAULT roles
/// </summary>
public sealed record CreateTenantRequest(
    [Required] [MaxLength(200)] string Name,
    [Required] [MaxLength(50)] string Code,
    string? ParentTenantId,
    [MaxLength(500)] string? Description,
    [MaxLength(500)] string? Address,
    List<string>? AvailablePermissionIds = null
);
