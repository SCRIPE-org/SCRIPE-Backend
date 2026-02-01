using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for creating a new admin
/// </summary>
public sealed record CreateAdminRequest(
    [Required] [MaxLength(100)] string Username,
    [Required] [MinLength(6)] string Password,
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    string? Notes,
    string? TenantId = null
);
