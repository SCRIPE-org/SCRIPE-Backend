using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Infrastructure.CrossModule;

/// <summary>
/// Default <see cref="IFacilityResourceProfileReader"/>: delegates to the module's own
/// repositories (all tenant-filtered at the DbContext level). The explicit
/// <c>profile.TenantId != tenantId</c> check is defense in depth, matching
/// <c>OrganizationCore.Infrastructure.CrossModule.SiteReader</c> — the loaded row's tenant is
/// verified rather than trusted as the only authorization.
/// </summary>
public sealed class FacilityResourceProfileReader : IFacilityResourceProfileReader
{
    private readonly IFacilityResourceProfileRepository _profiles;
    private readonly IFacilityRepository _facilities;
    private readonly IVenueProfileRepository _venueProfiles;

    public FacilityResourceProfileReader(
        IFacilityResourceProfileRepository profiles,
        IFacilityRepository facilities,
        IVenueProfileRepository venueProfiles)
    {
        _profiles = profiles;
        _facilities = facilities;
        _venueProfiles = venueProfiles;
    }

    public async Task<Result<FacilityResourceProfileSummary>> GetByIdAsync(
        Guid tenantId, Guid facilityResourceProfileId, CancellationToken ct = default)
    {
        var profile = await _profiles.GetByIdAsync(facilityResourceProfileId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant".
        if (profile is null || profile.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced resource profile was not found.");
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
            SiteId: siteId);
    }
}
