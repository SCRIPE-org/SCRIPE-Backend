using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

using Entity = Entities.AvailabilityWindow;

/// <summary>AvailabilityWindow repository interface.</summary>
public interface IAvailabilityWindowRepository : IRepository<Entity, Guid>
{
    /// <summary>Retrieves all non-deleted recurring weekly availability windows belonging to the specified calendar.</summary>
    Task<IReadOnlyList<Entity>> GetByCalendarIdAsync(
        Guid calendarId,
        CancellationToken ct = default
    );
}
