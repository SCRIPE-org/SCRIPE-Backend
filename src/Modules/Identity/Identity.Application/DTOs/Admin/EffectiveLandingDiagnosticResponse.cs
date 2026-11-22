using Identity.Application.DTOs.Menu;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// SRE explainability response for <c>GET /api/v1/admins/{id}/effective-landing</c> (contains zero secrets).
/// </summary>
public sealed record EffectiveLandingDiagnosticResponse(
    string AdminId,
    string? EffectiveTenantId,
    string ActiveContextKey,
    bool IsPlatformSuperAdmin,
    bool IsTenantSuperAdmin,
    bool IsMembershipContext,
    string? ActivePreferenceTarget,
    LandingResolutionDto Landing,
    IReadOnlyList<LandingResolutionCandidateTraceDto> RoleCandidates,
    IReadOnlyList<WorkspaceEntryDiagnosticDto>? WorkspaceEntries = null
);
