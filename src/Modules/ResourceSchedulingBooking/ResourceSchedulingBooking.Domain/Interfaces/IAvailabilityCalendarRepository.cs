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

    /// <summary>
    /// The Active calendar governing <paramref name="resourceId"/> at <paramref name="instantUtc"/>
    /// — i.e. <c>EffectiveFrom &lt;= instantUtc &lt; EffectiveTo</c> (or <c>EffectiveTo</c> null,
    /// open-ended), or null when no such calendar exists (the resource has no open availability
    /// at all — layer 1 of Architecture Map §7's precedence chain). Used by
    /// <c>IAvailabilityProjectionResolver</c> (Slice B) to find the base calendar for a booking
    /// request's start instant.
    /// </summary>
    Task<Entity?> GetActiveForResourceAsync(Guid resourceId, DateTime instantUtc, CancellationToken ct = default);
}
