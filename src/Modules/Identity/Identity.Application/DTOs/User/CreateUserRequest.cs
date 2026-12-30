using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.User;

/// <summary>
/// Request DTO for inviting a new operator via email setup link.
/// Creators never choose, see, or assign another operator's password; the invitee
/// activates their account and establishes their own credentials via the single-use setup link.
/// </summary>
/// <param name="Username">Unique operator username.</param>
/// <param name="FirstName">Operator first name.</param>
/// <param name="LastName">Operator last name.</param>
/// <param name="PhoneNumber">Operator phone number.</param>
/// <param name="Email">Required operator email address receiving the setup invitation.</param>
/// <param name="Notes">Optional operational notes.</param>
/// <param name="RoleIds">Optional list of encrypted role IDs to assign on creation.</param>
/// <param name="UserGroupIds">Optional list of encrypted user group IDs to assign on creation.</param>
/// <param name="TenantId">Encrypted tenant identifier, or null for platform operators.</param>
public sealed record CreateUserRequest(
    [Required] [MaxLength(100)] string Username,
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    [Required] [EmailAddress] [MaxLength(200)] string Email,
    string? Notes,
    List<string>? RoleIds,
    List<string>? UserGroupIds,
    string? TenantId = null
);
