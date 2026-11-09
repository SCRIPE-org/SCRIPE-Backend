using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for user registration
/// </summary>
public sealed record RegisterRequest(
    [Required] [MaxLength(100)] string Username,
    [Required] [MinLength(6)] string Password,
    [EmailAddress] [MaxLength(100)] string? Email,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    [Required] [MaxLength(100)] string TenantCode
);
