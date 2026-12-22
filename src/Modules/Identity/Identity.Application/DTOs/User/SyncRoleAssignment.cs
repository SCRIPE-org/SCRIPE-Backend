namespace Identity.Application.DTOs.User;

/// <summary>
/// Individual role assignment in sync request.
/// </summary>
public sealed record SyncRoleAssignment(
    string RoleId,
    string? TenantId = null,
    bool InheritToChildren = true
);
