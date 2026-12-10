using CatalogPricing.Application.Authorization;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;

namespace CatalogPricing.Application.Services;

/// <summary>
/// Validates existence, soft-delete exclusion, tenant boundary, and operational scope for
/// <see cref="CatalogPricingEntityTypeCatalog"/> bounded entities.
/// </summary>
public sealed class CatalogPricingEntityExistenceChecker(
    IOfferingRepository offerings,
    IPriceQuoteRepository quotes,
    IPriceSnapshotRepository snapshots,
    IResourceRentalOfferingRepository rentals,
    CatalogPricingOperationalScopeGuard scopeGuard,
    ICurrentUser currentUser,
    ISchedulableResourceReader? resources = null
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        CatalogPricingEntityTypeCatalog.OfferingKey,
        CatalogPricingEntityTypeCatalog.PriceQuoteKey,
        CatalogPricingEntityTypeCatalog.PriceSnapshotKey,
    ];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (entityId == Guid.Empty)
            return false;

        var resolvedTenant = tenantId ?? currentUser.EffectiveTenantId ?? currentUser.TenantId;
        if (
            resolvedTenant is not { } effectiveTenantId
            || effectiveTenantId == Guid.Empty
            || !currentUser.CanAccessTenant(effectiveTenantId)
        )
        {
            return false;
        }

        return entityTypeKey.ToLowerInvariant() switch
        {
            CatalogPricingEntityTypeCatalog.OfferingKey => await OfferingExistsInScopeAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            CatalogPricingEntityTypeCatalog.PriceQuoteKey => await QuoteExistsInScopeAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            CatalogPricingEntityTypeCatalog.PriceSnapshotKey => await SnapshotExistsInScopeAsync(
                entityId,
                effectiveTenantId,
                ct
            ),
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (entityIds.Count == 0)
            return new HashSet<Guid>();

        var resolvedTenant = tenantId ?? currentUser.EffectiveTenantId ?? currentUser.TenantId;
        if (
            resolvedTenant is not { } effectiveTenantId
            || effectiveTenantId == Guid.Empty
            || !currentUser.CanAccessTenant(effectiveTenantId)
        )
        {
            return new HashSet<Guid>();
        }

        var found = new HashSet<Guid>();
        foreach (var entityId in entityIds.Where(id => id != Guid.Empty).Distinct())
        {
            if (await ExistsAsync(entityTypeKey, entityId, effectiveTenantId, ct))
                found.Add(entityId);
        }

        return found;
    }

    private async Task<bool> OfferingExistsInScopeAsync(
        Guid offeringId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var offering = await offerings.GetByIdAsync(offeringId, ct);
        if (offering is null || offering.IsDeleted || offering.TenantId != tenantId)
            return false;

        Guid? profileId = null;
        Guid? resourceId = null;
        var rental = await rentals.GetByOfferingIdAsync(offering.Id, ct);
        if (rental is not null && !rental.IsDeleted && rental.ResourceId != Guid.Empty)
        {
            resourceId = rental.ResourceId;
            profileId = await TryResolveProfileIdAsync(tenantId, resourceId.Value, ct);
            if (!profileId.HasValue)
                return false;
        }

        return (
            await scopeGuard.EnsureCanAccessScopeAsync(
                tenantId,
                offering.BranchId,
                offering.SiteId,
                offering.DepartmentId,
                profileId,
                resourceId,
                ct
            )
        ).IsSuccess;
    }

    private async Task<bool> QuoteExistsInScopeAsync(
        Guid quoteId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var quote = await quotes.GetByIdAsync(quoteId, ct);
        if (quote is null || quote.IsDeleted || quote.TenantId != tenantId)
            return false;

        var profileId = quote.FacilityResourceProfileId;
        if (quote.SchedulableResourceId is { } qRes && qRes != Guid.Empty && !profileId.HasValue)
        {
            profileId = await TryResolveProfileIdAsync(tenantId, qRes, ct);
            if (!profileId.HasValue)
                return false;
        }

        return (
            await scopeGuard.EnsureCanAccessScopeAsync(
                tenantId,
                quote.BranchId,
                quote.SiteId,
                quote.DepartmentId,
                profileId,
                quote.SchedulableResourceId,
                ct
            )
        ).IsSuccess;
    }

    private async Task<bool> SnapshotExistsInScopeAsync(
        Guid snapshotId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var snapshot = await snapshots.GetByIdAsync(snapshotId, ct);
        if (snapshot is null || snapshot.IsDeleted || snapshot.TenantId != tenantId)
            return false;

        Guid? schedulableResourceId =
            snapshot.ResourceId == Guid.Empty ? null : snapshot.ResourceId;
        var profileId = snapshot.FacilityResourceProfileId;
        if (schedulableResourceId.HasValue && !profileId.HasValue)
        {
            profileId = await TryResolveProfileIdAsync(tenantId, schedulableResourceId.Value, ct);
            if (!profileId.HasValue)
                return false;
        }

        return (
            await scopeGuard.EnsureCanAccessScopeAsync(
                tenantId,
                snapshot.BranchId,
                snapshot.SiteId,
                snapshot.DepartmentId,
                profileId,
                schedulableResourceId,
                ct
            )
        ).IsSuccess;
    }

    private async Task<Guid?> TryResolveProfileIdAsync(
        Guid tenantId,
        Guid schedulableResourceId,
        CancellationToken ct
    )
    {
        if (resources is null || schedulableResourceId == Guid.Empty)
            return null;

        var res = await resources.GetByIdAsync(tenantId, schedulableResourceId, ct);
        return res.IsSuccess ? res.Value.FacilityResourceProfileId : null;
    }
}
