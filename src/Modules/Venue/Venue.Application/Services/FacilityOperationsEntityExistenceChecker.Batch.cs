using Core.Application.Abstractions;

namespace Venue.Application.Services;

/// <summary>
/// Batch existence and operational-scope helpers for <see cref="FacilityOperationsEntityExistenceChecker"/>.
/// </summary>
public sealed partial class FacilityOperationsEntityExistenceChecker
{
    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (
            currentUser is null
            || scopeAccessResolver is null
            || string.IsNullOrWhiteSpace(entityTypeKey)
            || entityIds.Count == 0
        )
        {
            return new HashSet<Guid>();
        }

        var idSet = entityIds.Where(id => id != Guid.Empty).ToHashSet();
        if (idSet.Count == 0)
            return new HashSet<Guid>();

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        return normalizedKey switch
        {
            "venue.venue-profile" or "facilityoperations.venue-profile" =>
                await ExistsVenueProfileBatchAsync(idSet, tenantId, ct),
            "venue.facility" or "facilityoperations.facility" => await ExistsFacilityBatchAsync(
                idSet,
                tenantId,
                ct
            ),
            "venue.facility-resource-profile" or "facilityoperations.facility-resource-profile" =>
                await ExistsProfileBatchAsync(idSet, tenantId, ct),
            _ => new HashSet<Guid>(),
        };
    }

    private async Task<IReadOnlySet<Guid>> ExistsVenueProfileBatchAsync(
        HashSet<Guid> idSet,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = (await venueProfiles.FindAsync(v => idSet.Contains(v.Id) && !v.IsDeleted, ct))
            .Where(v => IsTenantAuthorized(v.TenantId, requestedTenantId))
            .ToList();
        var allowed = new HashSet<Guid>();
        foreach (var group in rows.GroupBy(v => v.TenantId!.Value))
        {
            var targets = group
                .Select(v => new OperationalScopeTarget(v.SiteId, Guid.Empty, Guid.Empty))
                .Distinct()
                .ToArray();
            var accessibleSites = (
                await scopeAccessResolver!.GetAccessibleSiteIdsAsync(group.Key, targets, ct)
            ).ToHashSet();
            foreach (var v in group.Where(v => accessibleSites.Contains(v.SiteId)))
                allowed.Add(v.Id);
        }

        return allowed;
    }

    private async Task<IReadOnlySet<Guid>> ExistsFacilityBatchAsync(
        HashSet<Guid> idSet,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = (await facilities.FindAsync(f => idSet.Contains(f.Id) && !f.IsDeleted, ct))
            .Where(f => IsTenantAuthorized(f.TenantId, requestedTenantId))
            .ToList();
        if (rows.Count == 0)
            return new HashSet<Guid>();

        var venueIds = rows.Select(f => f.VenueProfileId).ToHashSet();
        var venueMap = (
            await venueProfiles.FindAsync(v => venueIds.Contains(v.Id) && !v.IsDeleted, ct)
        ).ToDictionary(v => v.Id);

        var allowed = new HashSet<Guid>();
        foreach (var group in rows.GroupBy(f => f.TenantId!.Value))
        {
            var resolved = group
                .Where(f =>
                    venueMap.TryGetValue(f.VenueProfileId, out var venue)
                    && venue.TenantId == f.TenantId
                )
                .Select(f =>
                    (
                        f.Id,
                        Target: new OperationalScopeTarget(
                            venueMap[f.VenueProfileId].SiteId,
                            f.Id,
                            Guid.Empty
                        )
                    )
                )
                .ToList();
            if (resolved.Count == 0)
                continue;

            var accessibleFacilities = (
                await scopeAccessResolver!.GetAccessibleFacilityIdsAsync(
                    group.Key,
                    resolved.Select(x => x.Target).ToArray(),
                    ct
                )
            ).ToHashSet();
            foreach (var item in resolved.Where(x => accessibleFacilities.Contains(x.Id)))
                allowed.Add(item.Id);
        }

        return allowed;
    }

    private async Task<IReadOnlySet<Guid>> ExistsProfileBatchAsync(
        HashSet<Guid> idSet,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var rows = (
            await facilityResourceProfiles.FindAsync(p => idSet.Contains(p.Id) && !p.IsDeleted, ct)
        )
            .Where(p => IsTenantAuthorized(p.TenantId, requestedTenantId))
            .ToList();
        if (rows.Count == 0)
            return new HashSet<Guid>();

        var facilityIds = rows.Select(p => p.FacilityId).ToHashSet();
        var facilityMap = (
            await facilities.FindAsync(f => facilityIds.Contains(f.Id) && !f.IsDeleted, ct)
        ).ToDictionary(f => f.Id);

        var venueIds = facilityMap.Values.Select(f => f.VenueProfileId).ToHashSet();
        var venueMap = (
            await venueProfiles.FindAsync(v => venueIds.Contains(v.Id) && !v.IsDeleted, ct)
        ).ToDictionary(v => v.Id);

        var allowed = new HashSet<Guid>();
        foreach (var group in rows.GroupBy(p => p.TenantId!.Value))
        {
            var resolved = new List<(Guid ProfileId, OperationalScopeTarget Target)>();
            foreach (var p in group)
            {
                if (
                    facilityMap.TryGetValue(p.FacilityId, out var facility)
                    && facility.TenantId == p.TenantId
                    && venueMap.TryGetValue(facility.VenueProfileId, out var venue)
                    && venue.TenantId == p.TenantId
                )
                {
                    resolved.Add(
                        (p.Id, new OperationalScopeTarget(venue.SiteId, facility.Id, p.Id))
                    );
                }
            }

            if (resolved.Count == 0)
                continue;

            var accessibleProfiles = (
                await scopeAccessResolver!.GetAccessibleResourceIdsAsync(
                    group.Key,
                    resolved.Select(x => x.Target).ToArray(),
                    ct
                )
            ).ToHashSet();
            foreach (var item in resolved.Where(x => accessibleProfiles.Contains(x.ProfileId)))
                allowed.Add(item.ProfileId);
        }

        return allowed;
    }
}
