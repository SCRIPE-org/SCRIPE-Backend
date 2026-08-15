using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.MaintenanceBlock;

/// <summary>MaintenanceBlock repository interface.</summary>
public interface IMaintenanceBlockRepository : IRepository<Entity, Guid>
{
    /// <summary>Maintenance blocks for the resource whose [StartUtc, EndUtc) overlaps [startUtc, endUtc).</summary>
    Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId, DateTime startUtc, DateTime endUtc, CancellationToken ct = default);
}
