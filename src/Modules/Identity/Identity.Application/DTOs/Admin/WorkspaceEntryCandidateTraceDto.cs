namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Diagnostic trace record describing how a role's per-workspace start-page policy was ranked,
/// applied, or skipped during 6-tier resolution for an administrator.
/// </summary>
public sealed record WorkspaceEntryCandidateTraceDto(
    string RoleCode,
    string RoleName,
    int Priority,
    bool IsTenantScoped,
    bool IsTenantSuperAdmin,
    string? MenuSlug,
    string? Route,
    bool IsEnforced,
    string Outcome,
    string? OutcomeReason = null
);
