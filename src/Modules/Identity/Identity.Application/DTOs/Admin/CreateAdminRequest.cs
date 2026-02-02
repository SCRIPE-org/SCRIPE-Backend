using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for creating a new admin
/// RoleId is required - every admin must be assigned to a role at creation
/// </summary>
public sealed record CreateAdminRequest(
    [Required] [MaxLength(100)] string Username,
    [Required] [MinLength(6)] string Password,
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    string? Notes,
    [Required] string RoleId, // Required - every admin must have a role
    string? TenantId = null
);

