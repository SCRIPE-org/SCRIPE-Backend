using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Authorization;

/// <summary>
/// Applies Identity's operational-scope decision to Facility Operations' own authoritative
/// hierarchy. Facility Operations resolves its same-module Venue/Facility/Profile path; Identity
/// receives scalar coordinates only and never reaches this module's persistence.
/// </summary>
public class FacilityOperationalScopeGuard
{
    private readonly ICurrentUser _currentUser;
    private readonly IVenueProfileRepository _venues;
    private readonly IFacilityRepository _facilities;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly ILocalizer _l;

    public FacilityOperationalScopeGuard(
        ICurrentUser currentUser,
        IVenueProfileRepository venues,
        IFacilityRepository facilities,
        IOperationalScopeAccessResolver scope,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _venues = venues;
        _facilities = facilities;
        _scope = scope;
        _l = localizer;
    }

    public virtual async Task<Result> EnsureCanAccessSiteAsync(
        Guid tenantId,
        Guid siteId,
        CancellationToken ct = default
    ) =>
        await IsAllowedAsync(
            tenantId,
            new OperationalScopeTarget(siteId, Guid.Empty, Guid.Empty),
            ct
        )
            ? Result.Success()
            : NotFound("venueProfile");

    public virtual async Task<Result> EnsureCanAccessAsync(
        VenueProfile venue,
        CancellationToken ct = default
    )
    {
        if (!IsInCurrentTenant(venue.TenantId))
            return NotFound("venueProfile");

        return await EnsureCanAccessSiteAsync(venue.TenantId!.Value, venue.SiteId, ct);
    }

    public virtual async Task<Result> EnsureCanAccessAsync(
        Facility facility,
        CancellationToken ct = default
    )
    {
        if (!IsInCurrentTenant(facility.TenantId))
            return NotFound("facility");

        var venue = await _venues.GetByIdAsync(facility.VenueProfileId, ct);
        if (venue is null || venue.IsDeleted || venue.TenantId != facility.TenantId)
            return NotFound("facility");

        return await IsAllowedAsync(
            facility.TenantId!.Value,
            new OperationalScopeTarget(venue.SiteId, facility.Id, Guid.Empty),
            ct
        )
            ? Result.Success()
            : NotFound("facility");
    }

    public virtual async Task<Result> EnsureCanAccessAsync(
        FacilityResourceProfile profile,
        CancellationToken ct = default
    )
    {
        if (!IsInCurrentTenant(profile.TenantId))
            return NotFound("facilityResourceProfile");

        var facility = await _facilities.GetByIdAsync(profile.FacilityId, ct);
        if (facility is null || facility.IsDeleted || facility.TenantId != profile.TenantId)
            return NotFound("facilityResourceProfile");

        var venue = await _venues.GetByIdAsync(facility.VenueProfileId, ct);
        if (venue is null || venue.IsDeleted || venue.TenantId != profile.TenantId)
            return NotFound("facilityResourceProfile");

        return await IsAllowedAsync(
            profile.TenantId!.Value,
            new OperationalScopeTarget(venue.SiteId, facility.Id, profile.Id),
            ct
        )
            ? Result.Success()
            : NotFound("facilityResourceProfile");
    }

    private bool IsInCurrentTenant(Guid? tenantId) =>
        tenantId.HasValue
        && _currentUser.EffectiveTenantId.HasValue
        && _currentUser.EffectiveTenantId.Value == tenantId.Value;

    private Task<bool> IsAllowedAsync(
        Guid tenantId,
        OperationalScopeTarget target,
        CancellationToken ct
    ) => _scope.CanAccessAsync(tenantId, target, ct);

    private Result NotFound(string entity) =>
        Error.NotFound(ErrorCodes.NotFound, _l.NotFound(entity));
}
