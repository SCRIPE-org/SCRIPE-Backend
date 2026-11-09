using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.MaintenanceBlock;

/// <summary>MaintenanceBlock repository interface.</summary>
/// <summary>
/// Represents the IMaintenanceBlockRepository type.
/// </summary>
public interface IMaintenanceBlockRepository : IRepository<Entity, Guid>
{
    /// <summary>Maintenance blocks for the resource whose [StartUtc, EndUtc) overlaps [startUtc, endUtc).</summary>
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

    /// <summary>CAS linearization point for a maintenance block update. Zero rows means stale state.</summary>
    Task<int> TryAdvanceVersionAsync(Guid id, long expectedVersion, CancellationToken ct = default);
}
