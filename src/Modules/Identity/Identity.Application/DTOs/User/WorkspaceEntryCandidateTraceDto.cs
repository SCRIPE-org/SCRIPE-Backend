namespace Identity.Application.DTOs.User;

/// <summary>
/// Diagnostic trace record describing how a role's per-workspace start-page policy was ranked,
/// applied, or skipped during 6-tier resolution for an operator.
/// </summary>
public sealed record WorkspaceEntryCandidateTraceDto(
    string RoleCode,
    string RoleName,
    int Priority,
    bool IsTenantScoped,
    bool IsTenantSuperUser,
    string? MenuSlug,
    string? Route,
    bool IsEnforced,
    string Outcome,
    string? OutcomeReason = null
);
