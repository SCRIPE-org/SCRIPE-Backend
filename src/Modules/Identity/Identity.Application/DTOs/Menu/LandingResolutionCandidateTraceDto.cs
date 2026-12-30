namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Diagnostic trace entry describing how an individual role's landing configuration was ranked or skipped.
/// </summary>
public sealed record LandingResolutionCandidateTraceDto(
    string RoleCode,
    string RoleName,
    int Priority,
    bool IsTenantScoped,
    bool IsTenantSuperUser,
    string? DefaultLandingTarget,
    bool IsLandingEnforced,
    string Outcome,
    string? OutcomeReason = null
);
