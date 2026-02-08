namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for syncing admin roles (Nuke & Pave pattern).
/// </summary>
public sealed record SyncRolesRequest(
    IReadOnlyList<SyncRoleAssignment> Assignments,
    string? ScopeTenantId = null
);

/// <summary>
/// Individual role assignment in sync request.
/// </summary>
public sealed record SyncRoleAssignment(
    string RoleId,
    string? TenantId = null,
    bool InheritToChildren = true
);
