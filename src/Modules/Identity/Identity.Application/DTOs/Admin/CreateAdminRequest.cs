using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for creating a new admin
/// RoleIds is required - every admin must be assigned to at least one role at creation
/// </summary>
public sealed record CreateAdminRequest(
    [Required] [MaxLength(100)] string Username,
    [Required] [MinLength(6)] string Password,
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    [EmailAddress] [MaxLength(200)] string? Email,
    string? Notes,
    [Required] [MinLength(1)] List<string> RoleIds, // Required - at least one role
    string? TenantId = null
);
