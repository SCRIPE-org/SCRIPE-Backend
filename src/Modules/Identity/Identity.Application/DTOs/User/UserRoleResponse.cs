namespace Identity.Application.DTOs.User;

/// <summary>
/// Response DTO for user role assignment
/// </summary>
public sealed record UserRoleResponse(
    string RoleId,
    string RoleNameEn,
    string RoleNameAr,
    string RoleCode,
    string? TenantId,
    string? TenantName,
    bool InheritToChildren,
    DateTime? ExpiresAt,
    bool IsTenantSuperUser = false,
    int Priority = 0,
    bool IsPermissionLocked = false
);
