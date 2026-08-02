using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.SchedulableResource;

/// <summary>SchedulableResource repository interface.</summary>
public interface ISchedulableResourceRepository : IRepository<Entity, Guid>
{
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, string? search = null, CancellationToken ct = default);

    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Total non-deleted schedulable resources for the tenant — the Venue.MaxBookableResources quota boundary.</summary>
    Task<int> CountForTenantAsync(CancellationToken ct = default);

    /// <summary>
    /// Walks Parent links from <paramref name="startId"/> to the root, returning every ancestor
    /// id encountered (not including <paramref name="startId"/> itself). Used by the composition
    /// cycle guard: assigning a parent whose ancestor chain contains the resource itself would
    /// create a cycle.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAncestorIdsAsync(Guid startId, CancellationToken ct = default);

    Task<bool> HasChildrenAsync(Guid schedulableResourceId, CancellationToken ct = default);
}
