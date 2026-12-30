using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal, tenant-scoped fact needed by ResourceSchedulingBooking about a FacilityOperations
/// <c>FacilityResourceProfile</c>. Never FacilityOperations' owning-module entity — no EF
/// navigation or repository crosses this boundary.
/// </summary>
/// <param name="IsOperationallyReady">
/// True only when the profile itself, its owning Facility, and its owning VenueProfile are all
/// active — the rollup a caller needs without ever seeing Facility or VenueProfile directly.
/// </param>
/// <summary>
/// Represents the FacilityResourceProfileSummary type.
/// </summary>
public sealed record FacilityResourceProfileSummary(
    Guid FacilityResourceProfileId,
    Guid TenantId,
    string Name,
    bool IsOperationallyReady,
    bool HasOperatingPolicy,
    int UsageTypeCount,
    Guid FacilityId = default,
    Guid SiteId = default
);

/// <summary>
/// Minimal hierarchy coordinates for a set-based operational-scope decision. The Facility
/// module remains the authority for these facts; consumers receive no Facility entity or
/// persistence access.
/// </summary>
public sealed record FacilityResourceProfileScopeTarget(
    Guid FacilityResourceProfileId,
    Guid FacilityId,
    Guid SiteId
);

/// <summary>
/// Cross-module read access to FacilityOperations' FacilityResourceProfile aggregate.
///
/// FacilityOperations is a mandatory dependency for ResourceSchedulingBooking (same fail-closed
/// posture as D-25's <see cref="ISiteReader"/>/<see cref="IContactReader"/>/<see cref="IStaffReader"/>):
/// composition fails if no implementation is registered — there is no permissive no-op default.
/// A foreign or non-existent <paramref name="facilityResourceProfileId"/> returns the identical
/// NotFound outcome, so a caller can never distinguish "does not exist" from "exists in another
/// tenant" (enumeration-safe).
/// </summary>
public interface IFacilityResourceProfileReader
{
    Task<Result<FacilityResourceProfileSummary>> GetByIdAsync(
        Guid tenantId,
        Guid facilityResourceProfileId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns only same-tenant, resolvable profile hierarchy coordinates for a bounded
    /// collection of profile identities. Missing and foreign identities are omitted so callers
    /// cannot distinguish their existence.
    /// </summary>
    Task<IReadOnlyList<FacilityResourceProfileScopeTarget>> GetOperationalScopeTargetsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> facilityResourceProfileIds,
        CancellationToken ct = default
    );
}
