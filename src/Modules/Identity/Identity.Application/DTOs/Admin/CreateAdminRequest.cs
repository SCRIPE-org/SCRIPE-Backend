using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for creating a new admin.
/// Supports two modes:
/// 1. Email invitation (SendSetupEmail=true, default): Password not needed, Email required
/// 2. Manual password (SendSetupEmail=false): Password required, optional MustChangePassword
/// </summary>
/// <param name="Username">Unique administrator username.</param>
/// <param name="Password">Plaintext initial password (used when SendSetupEmail is false).</param>
/// <param name="FirstName">Administrator first name.</param>
/// <param name="LastName">Administrator last name.</param>
/// <param name="PhoneNumber">Administrator phone number.</param>
/// <param name="Email">Administrator email address.</param>
/// <param name="Notes">Optional administrative notes.</param>
/// <param name="RoleIds">Optional list of encrypted role IDs to assign on creation.</param>
/// <param name="UserGroupIds">Optional list of encrypted user group IDs to assign on creation.</param>
/// <param name="TenantId">Encrypted tenant identifier, or null for platform administrators.</param>
/// <param name="SendSetupEmail">When true (default), sends an email invitation for account setup. When false, uses the provided Password directly.</param>
/// <param name="MustChangePassword">Only valid when SendSetupEmail = false. Forces the admin to change their password on first login.</param>
public sealed record CreateAdminRequest(
    [Required] [MaxLength(100)] string Username,
    string? Password,
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    [EmailAddress] [MaxLength(200)] string? Email,
    string? Notes,
    List<string>? RoleIds, // Optional - validated by FluentValidation
    List<string>? UserGroupIds, // Optional - validated by FluentValidation
    string? TenantId = null,
    bool SendSetupEmail = true,
    bool MustChangePassword = false
);
