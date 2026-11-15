namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for syncing admin roles (Nuke &amp; Pave pattern).
/// </summary>
public sealed record SyncRolesRequest(
    IReadOnlyList<SyncRoleAssignment> Assignments,
    string? ScopeTenantId = null
);
