using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.MaintenanceBlock;

/// <summary>MaintenanceBlock repository interface.</summary>
public interface IMaintenanceBlockRepository : IRepository<Entity, Guid>
{
    /// <summary>Maintenance blocks for the resource whose [StartUtc, EndUtc) overlaps [startUtc, endUtc).</summary>
    Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    /// <summary>Retrieves maintenance blocks overlapping the specified UTC interval across the given resources.</summary>
    Task<IReadOnlyList<Entity>> GetOverlappingForResourcesAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    /// <summary>Returns a paged list of non-deleted maintenance blocks filtered optionally by resource.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        CancellationToken ct = default
    );

    /// <summary>Loads a non-tracked snapshot of the maintenance block identified by <paramref name="id"/>.</summary>
    Task<Entity?> GetSnapshotAsync(Guid id, CancellationToken ct = default);

    /// <summary>Loads a tracked maintenance block entity identified by <paramref name="id"/> for mutation.</summary>
    Task<Entity?> GetForUpdateAsync(Guid id, CancellationToken ct = default);

    /// <summary>CAS linearization point for a maintenance block update. Zero rows means stale state.</summary>
    Task<int> TryAdvanceVersionAsync(Guid id, long expectedVersion, CancellationToken ct = default);
}
