namespace Identity.Application.DTOs.User;

/// <summary>
/// Request DTO for syncing user roles (Nuke &amp; Pave pattern).
/// </summary>
public sealed record SyncRolesRequest(
    IReadOnlyList<SyncRoleAssignment> Assignments,
    string? ScopeTenantId = null
);
