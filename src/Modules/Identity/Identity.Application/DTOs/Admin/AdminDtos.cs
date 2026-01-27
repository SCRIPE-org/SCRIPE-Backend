using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// DTO for creating a new admin (POST)
/// </summary>
public sealed record CreateAdminRequest(
    [Required] [MaxLength(100)] string Username,
    [Required] [MinLength(6)] string Password,
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [EmailAddress] [MaxLength(100)] string? Email,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    string? Notes
);

/// <summary>
/// DTO for updating an existing admin (PUT)
/// </summary>
public sealed record UpdateAdminRequest(
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [EmailAddress] [MaxLength(100)] string? Email,
    [Phone] [MaxLength(20)] string? PhoneNumber,
    string? Notes,
    bool? IsActive
);

/// <summary>
/// DTO for partial admin update (PATCH)
/// </summary>
public sealed record PatchAdminRequest(
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? PhoneNumber = null,
    string? Notes = null,
    bool? IsActive = null
);

/// <summary>
/// DTO for admin response (GET)
/// </summary>
public sealed record AdminResponse(
    string Id, // Encrypted ID
    string Username,
    string? FirstName,
    string? LastName,
    string? Email,
    string? PhoneNumber,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? Notes,
    IReadOnlyList<AdminRoleResponse> Roles
);

/// <summary>
/// DTO for admin list response (GET list)
/// </summary>
public sealed record AdminListResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? Email,
    bool IsActive,
    DateTime? LastLoginAt
);

/// <summary>
/// DTO for admin role in response
/// </summary>
public sealed record AdminRoleResponse(
    string RoleId,
    string RoleName,
    string RoleCode,
    string? TenantId,
    string? TenantName,
    bool InheritToChildren,
    DateTime? ExpiresAt
);

/// <summary>
/// DTO for changing password
/// </summary>
public sealed record ChangePasswordRequest(
    [Required] [MinLength(6)] string CurrentPassword,
    [Required] [MinLength(6)] string NewPassword
);

/// <summary>
/// DTO for resetting password (by admin)
/// </summary>
public sealed record ResetPasswordRequest([Required] [MinLength(6)] string NewPassword);
