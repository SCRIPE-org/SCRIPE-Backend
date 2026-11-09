using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for creating a new admin.
/// Supports two modes:
/// 1. Email invitation (SendSetupEmail=true, default): Password not needed, Email required
/// 2. Manual password (SendSetupEmail=false): Password required, optional MustChangePassword
/// </summary>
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
    /// <summary>
    /// When true (default), sends an email invitation for account setup.
    /// When false, uses the provided Password directly.
    /// </summary>
    bool SendSetupEmail = true,
    /// <summary>
    /// Only valid when SendSetupEmail = false.
    /// Forces the admin to change their password on first login.
    /// </summary>
    bool MustChangePassword = false
);
