using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Interfaces;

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
        Guid resourceId,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        CancellationToken ct = default
    );

    /// <summary>Checks whether any other active calendar overlaps the requested effective date window for a resource.</summary>
    Task<bool> HasOverlappingActiveCalendarAsync(
        Guid resourceId,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        Guid excludeCalendarId,
        CancellationToken ct = default
    );

    /// <summary>Checks whether the resource has at least one active availability calendar usable at the given instant.</summary>
    Task<bool> HasAnyUsableActiveCalendarAsync(
        Guid resourceId,
        DateTime instantUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// The Active calendar governing <paramref name="resourceId"/> at <paramref name="instantUtc"/>
    /// — i.e. <c>EffectiveFrom &lt;= instantUtc &lt; EffectiveTo</c> (or <c>EffectiveTo</c> null,
    /// open-ended), or null when no such calendar exists (the resource has no open availability
    /// at all — layer 1 of Architecture Map Â§7's precedence chain). Used by
    /// <c>IAvailabilityProjectionResolver</c> (Slice B) to find the base calendar for a booking
    /// request's start instant.
    /// </summary>
    Task<Entity?> GetActiveForResourceAsync(
        Guid resourceId,
        DateTime instantUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// A single calendar by id with its <see cref="AvailabilityWindow"/> children eagerly loaded —
    /// the base <c>GetByIdAsync</c> does not include navigations, and no lazy-loading proxies are
    /// configured, so a GET-by-id read needs this dedicated method to return a calendar's actual
    /// weekly windows.
    /// </summary>
    Task<Entity?> GetByIdWithWindowsAsync(Guid id, CancellationToken ct = default);

    /// <summary>Loads an availability calendar and its recurring weekly windows tracked for update.</summary>
    Task<Entity?> GetByIdWithWindowsForUpdateAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Atomically advances the calendar version when it still equals <paramref name="expectedVersion"/>.
    /// The caller must keep this guarded update in the same transaction as the corresponding
    /// calendar/window mutation. Zero rows means a concurrent writer already won.
    /// </summary>
    Task<int> TryAdvanceVersionAsync(Guid id, long expectedVersion, CancellationToken ct = default);

    /// <summary>Paged availabilityCalendars, optionally scoped to one resource (the natural filter — a calendar always governs exactly one resource).</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        IReadOnlyCollection<Guid>? allowedResourceIds = null,
        CancellationToken ct = default
    );

    /// <summary>Retrieves active availability calendars and their windows for the given resources at <paramref name="instantUtc"/>.</summary>
    Task<IReadOnlyList<Entity>> GetActiveForResourcesAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime instantUtc,
        CancellationToken ct = default
    );
}
