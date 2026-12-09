using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>
/// Fail-closed existence and operational Site/Facility/Resource scope checker for Resource Scheduling
/// and Booking entities across cross-module references and <see cref="IEntityReadAuthorizer"/> checks.
/// </summary>
public sealed partial class ResourceSchedulingBookingEntityExistenceChecker(
    ISchedulableResourceRepository schedulableResources,
    IReservationRepository reservations,
    IBlackoutRepository blackouts,
    IMaintenanceBlockRepository maintenanceBlocks,
    IAvailabilityCalendarRepository availabilityCalendars,
    IAvailabilityExceptionRepository availabilityExceptions,
    ICurrentUser? currentUser = null,
    IOperationalScopeAccessResolver? scopeAccessResolver = null,
    IFacilityResourceProfileReader? resourceProfileReader = null
) : IEntityExistenceChecker
{
    /// <inheritdoc />
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "venue.schedulable-resource",
        "venue.reservation",
        "venue.blackout",
        "venue.maintenance-block",
        "venue.availability-calendar",
        "venue.availability-exception",
        "resourceschedulingbooking.schedulable-resource",
        "resourceschedulingbooking.reservation",
        "resourceschedulingbooking.blackout",
        "resourceschedulingbooking.maintenance-block",
        "resourceschedulingbooking.availability-calendar",
        "resourceschedulingbooking.availability-exception",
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
            || resourceProfileReader is null
            || string.IsNullOrWhiteSpace(entityTypeKey)
            || entityId == Guid.Empty
        )
        {
            return false;
        }

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        return normalizedKey switch
        {
            "venue.schedulable-resource" or "resourceschedulingbooking.schedulable-resource" =>
                await ExistsResourceAsync(entityId, tenantId, ct),
            "venue.reservation" or "resourceschedulingbooking.reservation" =>
                await ExistsResourceScopedChildAsync(
                    reservations,
                    r => r.ResourceId,
                    entityId,
                    tenantId,
                    ct
                ),
            "venue.blackout" or "resourceschedulingbooking.blackout" =>
                await ExistsResourceScopedChildAsync(
                    blackouts,
                    b => b.ResourceId,
                    entityId,
                    tenantId,
                    ct
                ),
            "venue.maintenance-block" or "resourceschedulingbooking.maintenance-block" =>
                await ExistsResourceScopedChildAsync(
                    maintenanceBlocks,
                    m => m.ResourceId,
                    entityId,
                    tenantId,
                    ct
                ),
            "venue.availability-calendar" or "resourceschedulingbooking.availability-calendar" =>
                await ExistsResourceScopedChildAsync(
                    availabilityCalendars,
                    c => c.ResourceId,
                    entityId,
                    tenantId,
                    ct
                ),
            "venue.availability-exception" or "resourceschedulingbooking.availability-exception" =>
                await ExistsResourceScopedChildAsync(
                    availabilityExceptions,
                    e => e.ResourceId,
                    entityId,
                    tenantId,
                    ct
                ),
            _ => false,
        };
    }

    private async Task<bool> ExistsResourceAsync(
        Guid resourceId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
    {
        var resource = await schedulableResources.GetByIdAsync(resourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || !IsTenantAuthorized(resource.TenantId, requestedTenantId)
        )
            return false;

        var tenantId = resource.TenantId!.Value;
        var profile = await resourceProfileReader!.GetByIdAsync(
            tenantId,
            resource.FacilityResourceProfileId,
            ct
        );
        if (
            !profile.IsSuccess
            || profile.Value.SiteId == Guid.Empty
            || profile.Value.FacilityId == Guid.Empty
        )
            return false;

        return await scopeAccessResolver!.CanAccessAsync(
            tenantId,
            new OperationalScopeTarget(profile.Value.SiteId, profile.Value.FacilityId, resource.Id),
            ct
        );
    }

    private async Task<bool> ExistsResourceScopedChildAsync<TEntity>(
        IRepository<TEntity, Guid> repo,
        Func<TEntity, Guid> resourceIdSelector,
        Guid entityId,
        Guid? requestedTenantId,
        CancellationToken ct
    )
        where TEntity : Entity<Guid>, ITenantAwareEntity, ISoftDeletable
    {
        var entity = await repo.GetByIdAsync(entityId, ct);
        if (
            entity is null
            || entity.IsDeleted
            || !IsTenantAuthorized(entity.TenantId, requestedTenantId)
        )
            return false;

        var resource = await schedulableResources.GetByIdAsync(resourceIdSelector(entity), ct);
        if (resource is null || resource.IsDeleted || resource.TenantId != entity.TenantId)
            return false;

        var tenantId = entity.TenantId!.Value;
        var profile = await resourceProfileReader!.GetByIdAsync(
            tenantId,
            resource.FacilityResourceProfileId,
            ct
        );
        if (
            !profile.IsSuccess
            || profile.Value.SiteId == Guid.Empty
            || profile.Value.FacilityId == Guid.Empty
        )
            return false;

        return await scopeAccessResolver!.CanAccessAsync(
            tenantId,
            new OperationalScopeTarget(profile.Value.SiteId, profile.Value.FacilityId, resource.Id),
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
