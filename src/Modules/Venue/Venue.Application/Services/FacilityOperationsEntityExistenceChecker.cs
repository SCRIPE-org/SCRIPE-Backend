using Core.Application.Abstractions;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>
/// Fail-closed existence and Site/Facility/Profile operational-scope checker for Facility Operations entities,
/// enforcing soft-delete filtering, tenant authorization, and operational scope across cross-module
/// references and <see cref="IEntityReadAuthorizer"/> owned-media checks.
/// </summary>
public sealed partial class FacilityOperationsEntityExistenceChecker(
    IVenueProfileRepository venueProfiles,
    IFacilityRepository facilities,
    IFacilityResourceProfileRepository facilityResourceProfiles,
    ICurrentUser? currentUser = null,
    IOperationalScopeAccessResolver? scopeAccessResolver = null
) : IEntityExistenceChecker
{
    /// <inheritdoc />
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "venue.venue-profile",
        "venue.facility",
        "venue.facility-resource-profile",
        "facilityoperations.venue-profile",
        "facilityoperations.facility",
        "facilityoperations.facility-resource-profile",
    ];

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (
            currentUser is null
            || scopeAccessResolver is null
            || string.IsNullOrWhiteSpace(entityTypeKey)
            || entityId == Guid.Empty
        )
        {
            return false;
        }

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        return normalizedKey switch
        {
            "venue.venue-profile" or "facilityoperations.venue-profile" =>
                await ExistsVenueProfileAsync(entityId, tenantId, ct),
            "venue.facility" or "facilityoperations.facility" => await ExistsFacilityAsync(
                entityId,
                tenantId,
                ct
            ),
            "venue.facility-resource-profile" or "facilityoperations.facility-resource-profile" =>
                await ExistsProfileAsync(entityId, tenantId, ct),
            _ => false,
        };
    }

    private async Task<bool> ExistsVenueProfileAsync(
        Guid id,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var venue = await venueProfiles.GetByIdAsync(id, ct);
        if (
            venue is null
            || venue.IsDeleted
            || !IsTenantAuthorized(venue.TenantId, requestedTenantId)
        )
            return false;

        return await scopeAccessResolver!.CanAccessAsync(
            venue.TenantId!.Value,
            new OperationalScopeTarget(venue.SiteId, Guid.Empty, Guid.Empty),
            ct
        );
    }

    private async Task<bool> ExistsFacilityAsync(
        Guid id,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var facility = await facilities.GetByIdAsync(id, ct);
        if (
            facility is null
            || facility.IsDeleted
            || !IsTenantAuthorized(facility.TenantId, requestedTenantId)
        )
            return false;

        var venue = await venueProfiles.GetByIdAsync(facility.VenueProfileId, ct);
        if (venue is null || venue.IsDeleted || venue.TenantId != facility.TenantId)
            return false;

        return await scopeAccessResolver!.CanAccessAsync(
            facility.TenantId!.Value,
            new OperationalScopeTarget(venue.SiteId, facility.Id, Guid.Empty),
            ct
        );
    }

    private async Task<bool> ExistsProfileAsync(
        Guid id,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var profile = await facilityResourceProfiles.GetByIdAsync(id, ct);
        if (
            profile is null
            || profile.IsDeleted
            || !IsTenantAuthorized(profile.TenantId, requestedTenantId)
        )
            return false;

        var facility = await facilities.GetByIdAsync(profile.FacilityId, ct);
        if (facility is null || facility.IsDeleted || facility.TenantId != profile.TenantId)
            return false;

        var venue = await venueProfiles.GetByIdAsync(facility.VenueProfileId, ct);
        if (venue is null || venue.IsDeleted || venue.TenantId != profile.TenantId)
            return false;

        return await scopeAccessResolver!.CanAccessAsync(
            profile.TenantId!.Value,
            new OperationalScopeTarget(venue.SiteId, facility.Id, profile.Id),
            ct
        );
    }

    private bool IsTenantAuthorized(Guid? entityTenantId, Guid? requestedTenantId)
    {
        if (entityTenantId is null || entityTenantId.Value == Guid.Empty)
            return false;

        if (requestedTenantId is { } explicitTenant)
            return entityTenantId.Value == explicitTenant
                && currentUser!.CanAccessTenant(explicitTenant);

        return currentUser!.EffectiveTenantId is { } effectiveTenant
            && effectiveTenant == entityTenantId.Value
            && currentUser.CanAccessTenant(effectiveTenant);
    }
}
