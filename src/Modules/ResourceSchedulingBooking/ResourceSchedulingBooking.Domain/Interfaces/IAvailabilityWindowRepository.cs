using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.AvailabilityWindow;

/// <summary>AvailabilityWindow repository interface.</summary>
public interface IAvailabilityWindowRepository : IRepository<Entity, Guid>
{
    Task<IReadOnlyList<Entity>> GetByCalendarIdAsync(Guid calendarId, CancellationToken ct = default);
}
