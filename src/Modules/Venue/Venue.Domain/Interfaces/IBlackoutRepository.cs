using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.Blackout;

/// <summary>Blackout repository interface.</summary>
public interface IBlackoutRepository : IRepository<Entity, Guid>
{
    /// <summary>Blackouts for the resource whose [StartUtc, EndUtc) overlaps [startUtc, endUtc).</summary>
    Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    /// <summary>Retrieves operational blackouts overlapping the specified UTC interval across the given resources.</summary>
    Task<IReadOnlyList<Entity>> GetOverlappingForResourcesAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    /// <summary>Returns a paged list of non-deleted blackouts filtered optionally by resource.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        CancellationToken ct = default
    );

    /// <summary>Loads a non-tracked snapshot of the blackout identified by <paramref name="id"/>.</summary>
    Task<Entity?> GetSnapshotAsync(Guid id, CancellationToken ct = default);

    /// <summary>Loads a tracked blackout entity identified by <paramref name="id"/> for mutation.</summary>
    Task<Entity?> GetForUpdateAsync(Guid id, CancellationToken ct = default);

    /// <summary>CAS linearization point for a blackout update. Zero rows means stale state.</summary>
    Task<int> TryAdvanceVersionAsync(Guid id, long expectedVersion, CancellationToken ct = default);
}
