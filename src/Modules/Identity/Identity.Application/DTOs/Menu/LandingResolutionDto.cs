namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Resolved post-login and context-switch landing destination with precedence and fallback diagnostics.
/// </summary>
public sealed record LandingResolutionDto(
    string TargetKind,
    string Route,
    string? WorkspaceKey,
    string SourceReason,
    bool IsEnforced,
    string? EnforcingRoleName,
    bool WasFallbackApplied = false,
    string? FallbackReason = null
);
