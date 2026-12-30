namespace Identity.Application.DTOs.User;

/// <summary>
/// Response DTO for user list (GET list)
/// </summary>
public sealed record UserListResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? ProfileImageUrl,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    string? TenantId,
    string? TenantName,
    bool IsSuperUser,
    IReadOnlyList<string> RoleNamesEn,
    IReadOnlyList<string> RoleNamesAr,
    IReadOnlyList<string> GroupNamesEn,
    IReadOnlyList<string> GroupNamesAr,
    string? Notes = null,
    bool CanModify = true,
    bool IsAccountActivated = true,
    bool MustChangePassword = false,
    bool IsProtected = false
);
