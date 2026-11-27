using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for inviting a new administrator via email setup link.
/// Creators never choose, see, or assign another administrator's password; the invitee
/// activates their account and establishes their own credentials via the single-use setup link.
/// </summary>
/// <param name="Username">Unique administrator username.</param>
/// <param name="FirstName">Administrator first name.</param>
/// <param name="LastName">Administrator last name.</param>
/// <param name="PhoneNumber">Administrator phone number.</param>
/// <param name="Email">Required administrator email address receiving the setup invitation.</param>
/// <param name="Notes">Optional administrative notes.</param>
/// <param name="RoleIds">Optional list of encrypted role IDs to assign on creation.</param>
/// <param name="UserGroupIds">Optional list of encrypted user group IDs to assign on creation.</param>
/// <param name="TenantId">Encrypted tenant identifier, or null for platform administrators.</param>
public sealed record CreateAdminRequest(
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
