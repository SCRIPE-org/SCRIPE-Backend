namespace Identity.Application.DTOs.Role;

/// <summary>
/// Single per-workspace start-page policy item for sparse role workspace entry updates.
/// </summary>
/// <param name="WorkspaceKey">Target workspace key (e.g. <c>crm</c>).</param>
/// <param name="Target">Structured leaf target token in <c>menu:&lt;slug&gt;</c> format.</param>
/// <param name="IsEnforced">When true, overrides personal admin overrides for non-Super-Admin holders.</param>
public sealed record RoleWorkspaceEntryPolicyItemRequest(
    string WorkspaceKey,
    string Target,
    bool IsEnforced = false
);
