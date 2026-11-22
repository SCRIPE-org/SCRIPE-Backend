using Identity.Application.DTOs.Menu;

namespace Identity.Application.Services;

/// <summary>
/// Detailed landing resolution output carrying candidate trace metadata for SRE diagnostics.
/// </summary>
public sealed record AdminLandingResolutionOutcome(
    LandingResolutionDto Landing,
    string? ActivePreferenceTarget,
    bool IsPlatformSuperAdmin,
    bool IsTenantSuperAdmin,
    IReadOnlyList<LandingResolutionCandidateTraceDto> RoleCandidates
);
