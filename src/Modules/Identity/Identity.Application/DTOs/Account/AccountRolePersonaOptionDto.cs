namespace Identity.Application.DTOs.Account;

/// <summary>
/// Role persona simulation preview for the RBAC inspector.
/// </summary>
/// <param name="RoleId">Unique identifier of the role.</param>
/// <param name="RoleName">Display name of the role.</param>
/// <param name="Description">Optional role description.</param>
/// <param name="IsSystemRole">Whether the role is a protected system role.</param>
/// <param name="PermissionCount">Total count of permissions attached to the role.</param>
/// <param name="SamplePermissions">Representative sample of permission codes included in the role.</param>
public sealed record AccountRolePersonaOptionDto(
    string RoleId,
    string RoleName,
    string? Description,
    bool IsSystemRole,
    int PermissionCount,
    IReadOnlyList<string> SamplePermissions
);
