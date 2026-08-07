using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.AvailabilityCalendar;

/// <summary>AvailabilityCalendar repository interface.</summary>
public interface IAvailabilityCalendarRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// True when an Active calendar already covers any part of [effectiveFrom, effectiveTo) for
    /// this resource. Used to keep "the base truth" for a resource unambiguous at any instant —
    /// two overlapping Active calendars would make layer 1 of the precedence chain ill-defined.
    /// </summary>
    Task<bool> HasOverlappingActiveCalendarAsync(
        Guid resourceId, DateTime effectiveFrom, DateTime? effectiveTo, CancellationToken ct = default);
}
