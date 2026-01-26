namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request to assign a role to an admin
/// </summary>
public sealed record AssignRoleRequest(
    string RoleId,
    string? SiteId = null,
    bool InheritToChildren = false,
    DateTime? ExpiresAt = null
);

/// <summary>
/// Request to assign permissions to a role
/// </summary>
public sealed record AssignPermissionsRequest(
    IReadOnlyList<PermissionAssignment> Permissions
);

/// <summary>
/// Permission assignment with optional overrides
/// </summary>
public sealed record PermissionAssignment(
    string PermissionId,
    string? ScopeOverride = null,
    IReadOnlyList<string>? RestrictedFields = null
);
