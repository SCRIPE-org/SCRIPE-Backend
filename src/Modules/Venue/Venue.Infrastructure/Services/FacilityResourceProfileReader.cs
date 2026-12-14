using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Services;

/// <summary>
/// Default <see cref="IFacilityResourceProfileReader"/>: delegates to the module's own
/// repositories (all tenant-filtered at the DbContext level). The explicit
/// <c>profile.TenantId != tenantId</c> check is defense in depth, matching
/// <c>OrganizationCore.Infrastructure.Services.SiteReader</c> — the loaded row's tenant is
/// verified rather than trusted as the only authorization.
/// </summary>
public sealed class FacilityResourceProfileReader : IFacilityResourceProfileReader
{
    private readonly IFacilityResourceProfileRepository _profiles;
    private readonly IFacilityRepository _facilities;
    private readonly IVenueProfileRepository _venueProfiles;
    private readonly VenueDbContext _context;

    /// <summary>Initializes a new instance of the <see cref="FacilityResourceProfileReader"/> class.</summary>
    public FacilityResourceProfileReader(
        IFacilityResourceProfileRepository profiles,
        IFacilityRepository facilities,
        IVenueProfileRepository venueProfiles,
        VenueDbContext context
    )
    {
        _profiles = profiles;
        _facilities = facilities;
        _venueProfiles = venueProfiles;
        _context = context;
    }

    /// <inheritdoc />
    public async Task<Result<FacilityResourceProfileSummary>> GetByIdAsync(
        Guid tenantId,
        Guid facilityResourceProfileId,
        CancellationToken ct = default
    )
    {
        var profile = await _profiles.GetByIdAsync(facilityResourceProfileId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant".
        if (profile is null || profile.TenantId != tenantId)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced resource profile was not found."
            );
        }

        var isReady = profile.IsActive;
        Guid siteId = default;

        var facility = await _facilities.GetByIdAsync(profile.FacilityId, ct);
        if (facility is null || facility.TenantId != tenantId || !facility.IsActive)
        {
            isReady = false;
        }
        else
        {
            var venue = await _venueProfiles.GetByIdAsync(facility.VenueProfileId, ct);
            if (venue is null || venue.TenantId != tenantId || !venue.IsActive)
            {
                isReady = false;
            }
            else
            {
                siteId = venue.SiteId;
            }
        }

        return new FacilityResourceProfileSummary(
            profile.Id,
            tenantId,
            profile.Name,
            IsOperationallyReady: isReady,
            HasOperatingPolicy: profile.OperatingPolicy is not null,
            UsageTypeCount: profile.UsageTypes.Count,
            FacilityId: facility?.Id ?? default,
            SiteId: siteId
        );
    }

    /// <inheritdoc />
    public async Task<
        IReadOnlyList<FacilityResourceProfileScopeTarget>
    > GetOperationalScopeTargetsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> facilityResourceProfileIds,
        CancellationToken ct = default
    )
    {
        var ids = facilityResourceProfileIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return [];
        }

        // This query stays entirely in Facility Operations. It deliberately emits only scalar
        // hierarchy facts, preserving the existing single-item reader's fail-closed posture for
        // a missing or soft-deleted Profile/Facility/Venue while keeping Oracle IN batches <= 500.
        var results = new List<FacilityResourceProfileScopeTarget>(ids.Length);
        foreach (var batch in ids.Chunk(500))
        {
            var batchTargets = await (
                from profile in _context.FacilityResourceProfiles.AsNoTracking()
                join facility in _context.Facilities.AsNoTracking()
                    on profile.FacilityId equals facility.Id
                join venue in _context.VenueProfiles.AsNoTracking()
                    on facility.VenueProfileId equals venue.Id
                where
                    batch.Contains(profile.Id)
                    && !profile.IsDeleted
                    && !facility.IsDeleted
                    && !venue.IsDeleted
                    && profile.TenantId == tenantId
                    && facility.TenantId == tenantId
                    && venue.TenantId == tenantId
                select new FacilityResourceProfileScopeTarget(
                    profile.Id,
                    facility.Id,
                    facility.IsActive && venue.IsActive ? venue.SiteId : Guid.Empty
                )
            ).ToListAsync(ct);

            results.AddRange(batchTargets);
        }

        return results;
    }
}
