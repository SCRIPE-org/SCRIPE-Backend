using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.SchedulableResource;

/// <summary>SchedulableResource repository interface.</summary>
public interface ISchedulableResourceRepository : IRepository<Entity, Guid>
{
    /// <summary>Returns a paged list of non-deleted schedulable resources matching optional search and profile filters.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyCollection<Guid>? facilityResourceProfileIds = null,
        IReadOnlyCollection<Guid>? allowedIds = null,
        CancellationToken ct = default
    );

    /// <summary>Returns a paged, server-sorted list of non-deleted schedulable resources using allowlisted column keys.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid>? facilityResourceProfileIds,
        IReadOnlyCollection<Guid>? allowedIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, facilityResourceProfileIds, allowedIds, ct);

    /// <summary>Checks whether another non-deleted schedulable resource already uses the given name.</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Total non-deleted schedulable resources for the tenant — the Venue.MaxBookableResources quota boundary.</summary>
    Task<int> CountForTenantAsync(CancellationToken ct = default);

    /// <summary>
    /// The Facility profile identities referenced by active RSB resources. This is intentionally
    /// scalar-only: callers must resolve operational hierarchy/scope through Core contracts.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetFacilityResourceProfileIdsAsync(CancellationToken ct = default);

    /// <summary>
    /// Walks Parent links from <paramref name="startId"/> to the root, returning every ancestor
    /// id encountered (not including <paramref name="startId"/> itself). Used by the composition
    /// cycle guard: assigning a parent whose ancestor chain contains the resource itself would
    /// create a cycle.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAncestorIdsAsync(Guid startId, CancellationToken ct = default);

    /// <summary>Checks whether any active child schedulable resources reference <paramref name="schedulableResourceId"/>.</summary>
    Task<bool> HasChildrenAsync(Guid schedulableResourceId, CancellationToken ct = default);

    /// <summary>
    /// True when any reservation still references the resource, including soft-deleted rows.
    /// The physical restrictive foreign key remains until the reservation is purged, so allowing
    /// the resource to be soft-deleted first would leave a row the purge job can never remove.
    /// </summary>
    Task<IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)>> GetAllTargetsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether any reservations reference <paramref name="schedulableResourceId"/>.</summary>
    Task<bool> HasReservationsAsync(Guid schedulableResourceId, CancellationToken ct = default);

    /// <summary>Batch-loads non-deleted schedulable resources matching the supplied identifiers.</summary>
    Task<IReadOnlyList<Entity>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    );
}
