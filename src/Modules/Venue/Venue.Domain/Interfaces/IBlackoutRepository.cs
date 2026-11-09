using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.Blackout;

/// <summary>Blackout repository interface.</summary>
/// <summary>
/// Represents the IBlackoutRepository type.
/// </summary>
public interface IBlackoutRepository : IRepository<Entity, Guid>
{
    /// <summary>Blackouts for the resource whose [StartUtc, EndUtc) overlaps [startUtc, endUtc).</summary>
    Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<Entity>> GetOverlappingForResourcesAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        CancellationToken ct = default
    );

    Task<Entity?> GetSnapshotAsync(Guid id, CancellationToken ct = default);
    Task<Entity?> GetForUpdateAsync(Guid id, CancellationToken ct = default);

    /// <summary>CAS linearization point for a blackout update. Zero rows means stale state.</summary>
    Task<int> TryAdvanceVersionAsync(Guid id, long expectedVersion, CancellationToken ct = default);
}
