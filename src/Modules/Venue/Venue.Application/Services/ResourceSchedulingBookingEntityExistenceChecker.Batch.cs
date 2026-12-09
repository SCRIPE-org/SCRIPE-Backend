using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Venue.Application.Services;

/// <summary>
/// Batch existence and operational-scope helpers for <see cref="ResourceSchedulingBookingEntityExistenceChecker"/>.
/// </summary>
public sealed partial class ResourceSchedulingBookingEntityExistenceChecker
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
            || resourceProfileReader is null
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
            "venue.schedulable-resource" or "resourceschedulingbooking.schedulable-resource" =>
                await ExistsResourceBatchAsync(idSet, tenantId, ct),
            "venue.reservation" or "resourceschedulingbooking.reservation" =>
                await ExistsResourceScopedBatchAsync(
                    reservations,
                    r => r.Id,
                    r => r.ResourceId,
                    idSet,
                    tenantId,
                    ct
                ),
            "venue.blackout" or "resourceschedulingbooking.blackout" =>
                await ExistsResourceScopedBatchAsync(
                    blackouts,
                    b => b.Id,
                    b => b.ResourceId,
                    idSet,
                    tenantId,
                    ct
                ),
            "venue.maintenance-block" or "resourceschedulingbooking.maintenance-block" =>
                await ExistsResourceScopedBatchAsync(
                    maintenanceBlocks,
                    m => m.Id,
                    m => m.ResourceId,
                    idSet,
                    tenantId,
                    ct
                ),
            "venue.availability-calendar" or "resourceschedulingbooking.availability-calendar" =>
                await ExistsResourceScopedBatchAsync(
                    availabilityCalendars,
                    c => c.Id,
                    c => c.ResourceId,
                    idSet,
                    tenantId,
                    ct
                ),
            "venue.availability-exception" or "resourceschedulingbooking.availability-exception" =>
                await ExistsResourceScopedBatchAsync(
                    availabilityExceptions,
                    e => e.Id,
                    e => e.ResourceId,
                    idSet,
                    tenantId,
                    ct
                ),
            _ => new HashSet<Guid>(),
        };
    }

    private async Task<IReadOnlySet<Guid>> ExistsResourceBatchAsync(
        HashSet<Guid> idSet,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var resources = (
            await schedulableResources.FindAsync(r => idSet.Contains(r.Id) && !r.IsDeleted, ct)
        )
            .Where(r => IsTenantAuthorized(r.TenantId, requestedTenantId))
            .ToList();
        return await FilterResourcesByScopeAsync(
            resources.Select(r => (EntityId: r.Id, TenantId: r.TenantId!.Value, Resource: r)),
            ct
        );
    }

    private async Task<IReadOnlySet<Guid>> ExistsResourceScopedBatchAsync<TEntity>(
        IRepository<TEntity, Guid> repo,
        Func<TEntity, Guid> idSelector,
        Func<TEntity, Guid> resourceIdSelector,
        HashSet<Guid> idSet,
        Guid? requestedTenantId,
        CancellationToken ct
    )
        where TEntity : Entity<Guid>, ITenantAwareEntity, ISoftDeletable
    {
        var rows = (await repo.FindAsync(e => idSet.Contains(e.Id) && !e.IsDeleted, ct))
            .Where(e => IsTenantAuthorized(e.TenantId, requestedTenantId))
            .ToList();
        if (rows.Count == 0)
            return new HashSet<Guid>();

        var resourceIds = rows.Select(resourceIdSelector).ToHashSet();
        var resourceMap = (
            await schedulableResources.FindAsync(
                r => resourceIds.Contains(r.Id) && !r.IsDeleted,
                ct
            )
        ).ToDictionary(r => r.Id);

        var paired = rows.Where(e =>
                resourceMap.TryGetValue(resourceIdSelector(e), out var resource)
                && resource.TenantId == e.TenantId
            )
            .Select(e => (idSelector(e), e.TenantId!.Value, resourceMap[resourceIdSelector(e)]))
            .ToList();

        return await FilterResourcesByScopeAsync(paired, ct);
    }

    private async Task<IReadOnlySet<Guid>> FilterResourcesByScopeAsync(
        IEnumerable<(
            Guid EntityId,
            Guid TenantId,
            Domain.Entities.SchedulableResource Resource
        )> items,
        CancellationToken ct
    )
    {
        var allowed = new HashSet<Guid>();
        foreach (var group in items.GroupBy(x => x.TenantId))
        {
            var tenantId = group.Key;
            var profileTargets = new Dictionary<Guid, (Guid SiteId, Guid FacilityId)>();
            foreach (
                var profileId in group.Select(x => x.Resource.FacilityResourceProfileId).Distinct()
            )
            {
                var profile = await resourceProfileReader!.GetByIdAsync(tenantId, profileId, ct);
                if (
                    profile.IsSuccess
                    && profile.Value.SiteId != Guid.Empty
                    && profile.Value.FacilityId != Guid.Empty
                )
                {
                    profileTargets[profileId] = (profile.Value.SiteId, profile.Value.FacilityId);
                }
            }

            var resolved = group
                .Where(x => profileTargets.ContainsKey(x.Resource.FacilityResourceProfileId))
                .Select(x =>
                {
                    var coords = profileTargets[x.Resource.FacilityResourceProfileId];
                    return (
                        x.EntityId,
                        ResourceId: x.Resource.Id,
                        Target: new OperationalScopeTarget(
                            coords.SiteId,
                            coords.FacilityId,
                            x.Resource.Id
                        )
                    );
                })
                .ToList();
            if (resolved.Count == 0)
                continue;

            var accessibleIds = (
                await scopeAccessResolver!.GetAccessibleResourceIdsAsync(
                    tenantId,
                    resolved.Select(x => x.Target).Distinct().ToArray(),
                    ct
                )
            ).ToHashSet();
            foreach (var item in resolved.Where(x => accessibleIds.Contains(x.ResourceId)))
                allowed.Add(item.EntityId);
        }

        return allowed;
    }
}
