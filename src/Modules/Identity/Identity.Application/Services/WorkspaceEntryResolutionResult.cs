using Identity.Application.DTOs.Admin;

namespace Identity.Application.Services;

/// <summary>
/// Internal resolution result produced by the 6-tier per-workspace entry start-page resolver.
/// </summary>
internal sealed record WorkspaceEntryResolutionResult(
    string WorkspaceKey,
    string? EffectiveHomeRoute,
    string? EffectiveHomeSource,
    string? EffectiveHomeMenuSlug,
    string? EffectiveHomeLabelEn,
    string? EffectiveHomeLabelAr,
    bool IsEnforced,
    string? EnforcingRoleName,
    string? WinningRoleCode,
    string? AttemptedTarget,
    bool WasFallbackApplied,
    string? FallbackReason,
    IReadOnlyList<WorkspaceEntryCandidateTraceDto> RoleCandidates
);
