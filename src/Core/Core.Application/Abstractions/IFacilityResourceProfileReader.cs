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
public sealed record FacilityResourceProfileSummary(
    Guid FacilityResourceProfileId,
    Guid TenantId,
    string Name,
    bool IsOperationallyReady,
    bool HasOperatingPolicy,
    int UsageTypeCount,
    Guid FacilityId = default,
    Guid SiteId = default);

/// <summary>
/// Cross-module read access to FacilityOperations' FacilityResourceProfile aggregate.
///
/// FacilityOperations is a mandatory dependency for ResourceSchedulingBooking (same fail-closed
/// posture as D-25's <see cref="ISiteReader"/>/<see cref="IPartyReader"/>/<see cref="IStaffReader"/>):
/// composition fails if no implementation is registered — there is no permissive no-op default.
/// A foreign or non-existent <paramref name="facilityResourceProfileId"/> returns the identical
/// NotFound outcome, so a caller can never distinguish "does not exist" from "exists in another
/// tenant" (enumeration-safe).
/// </summary>
public interface IFacilityResourceProfileReader
{
    Task<Result<FacilityResourceProfileSummary>> GetByIdAsync(
        Guid tenantId, Guid facilityResourceProfileId, CancellationToken ct = default);
}
