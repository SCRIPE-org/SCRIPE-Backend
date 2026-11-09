using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.AvailabilityWindow;

/// <summary>AvailabilityWindow repository interface.</summary>
/// <summary>
/// Represents the IAvailabilityWindowRepository type.
/// </summary>
public interface IAvailabilityWindowRepository : IRepository<Entity, Guid>
{
    Task<IReadOnlyList<Entity>> GetByCalendarIdAsync(
        Guid calendarId,
        CancellationToken ct = default
    );
}
