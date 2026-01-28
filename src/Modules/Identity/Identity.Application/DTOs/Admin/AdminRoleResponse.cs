namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Response DTO for admin role assignment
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
