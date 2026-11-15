namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Response DTO for a role assigned to a user group.
/// </summary>
public sealed record UserGroupRoleResponse(
    string RoleId,
    string NameEn,
    string NameAr,
    string Code,
    int PermissionCount
);
