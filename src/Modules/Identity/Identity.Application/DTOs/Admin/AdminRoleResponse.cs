namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Response DTO for admin role assignment
/// </summary>
public sealed record AdminRoleResponse(
    string RoleId,
    string RoleNameEn,
    string RoleNameAr,
    string RoleCode,
    string? TenantId,
    string? TenantName,
    bool InheritToChildren,
    DateTime? ExpiresAt,
    bool IsTenantSuperAdmin = false,
    int Priority = 0,
    bool IsPermissionLocked = false
);
