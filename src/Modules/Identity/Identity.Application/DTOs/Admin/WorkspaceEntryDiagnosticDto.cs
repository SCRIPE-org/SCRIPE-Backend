namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Diagnostic breakdown of the effective start-page resolution for a single accessible workspace
/// in an administrator's active context.
/// </summary>
public sealed record WorkspaceEntryDiagnosticDto(
    string WorkspaceKey,
    string WorkspaceNameEn,
    string WorkspaceNameAr,
    string? ResolvedRoute,
    string? EffectiveHomeSource,
    string? EffectiveHomeMenuSlug,
    bool IsEnforced,
    string? EnforcingRoleName,
    bool WasFallbackApplied,
    string? FallbackReason,
    IReadOnlyList<WorkspaceEntryCandidateTraceDto> RoleCandidates
);
