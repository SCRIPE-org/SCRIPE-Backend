using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.AvailabilityException;

/// <summary>AvailabilityException repository interface.</summary>
public interface IAvailabilityExceptionRepository : IRepository<Entity, Guid>
{
    /// <summary>Exceptions for the resource whose [StartUtc, EndUtc) overlaps [startUtc, endUtc).</summary>
    Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId, DateTime startUtc, DateTime endUtc, CancellationToken ct = default);
}
