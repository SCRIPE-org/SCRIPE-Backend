using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.User;

/// <summary>
/// DTO for creating a new user (POST - Registration)
/// </summary>
public sealed record CreateUserRequest(
    [Required][MaxLength(100)] string Username,
    [Required][MinLength(6)] string Password,
    [EmailAddress][MaxLength(100)] string? Email,
    [Phone][MaxLength(20)] string? PhoneNumber
);

/// <summary>
/// DTO for updating user profile (PUT)
/// </summary>
public sealed record UpdateUserRequest(
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [MaxLength(100)] string? MiddleName,
    DateTime? BirthDate,
    int? Gender,
    [MaxLength(100)] string? Country,
    [MaxLength(100)] string? Government,
    [MaxLength(100)] string? City,
    string? Notes
);

/// <summary>
/// DTO for user response (GET)
/// </summary>
public sealed record UserResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? MiddleName,
    string? Email,
    bool IsEmailVerified,
    string? PhoneNumber,
    bool IsPhoneVerified,
    DateTime? BirthDate,
    int? Gender,
    string? ImageUrl,
    string? Country,
    string? Government,
    string? City,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt
);

/// <summary>
/// DTO for user list response
/// </summary>
public sealed record UserListResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? Email,
    bool IsActive
);
