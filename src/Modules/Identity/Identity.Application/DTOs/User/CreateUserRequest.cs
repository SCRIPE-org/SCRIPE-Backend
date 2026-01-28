using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.User;

/// <summary>
/// Request DTO for creating a new user (Registration)
/// </summary>
public sealed record CreateUserRequest(
    [Required] [MaxLength(100)] string Username,
    [Required] [MinLength(6)] string Password,
    [EmailAddress] [MaxLength(100)] string? Email,
    [Phone] [MaxLength(20)] string? PhoneNumber
);
