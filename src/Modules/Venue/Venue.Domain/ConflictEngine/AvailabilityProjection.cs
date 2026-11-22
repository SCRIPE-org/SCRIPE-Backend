namespace Venue.Domain.ConflictEngine;

/// <summary>
/// The already-resolved availability for one resource: the union of intervals during which the
/// resource may be booked at all, after a sibling precedence-resolution function has applied
/// AvailabilityCalendar/Window (base) → AvailabilityException (override) → Blackout (blocking)
/// → MaintenanceBlock (blocking) → private/internal block → agreement reserved window
/// (Architecture Map §7 / §3, "Availability precedence").
///
/// <see cref="ConflictEvaluator"/> never sees the raw calendar/exception/blackout rows and never
/// re-derives precedence itself — that resolution is a sibling agent's responsibility. This type
/// is the fresh contract between the two: a resource id plus the resolved open intervals. A hard
/// safety closure (<c>Blackout.HardBlock</c>) that precedence resolution refused to reopen simply
/// has no corresponding entry in <see cref="OpenIntervals"/> — there is no override parameter
/// anywhere in this API, by construction, so <see cref="ConflictEvaluator.Evaluate"/> has no way to
/// bypass whatever the projection says.
/// </summary>
public sealed record AvailabilityProjection
{
    /// <summary>Identifier of the resource whose resolved availability is represented.</summary>
    public Guid ResourceId { get; }

    /// <summary>Resolved open (bookable) intervals, in any order. An empty list means the
    /// resource has no open availability at all.</summary>
    public IReadOnlyList<TimeInterval> OpenIntervals { get; }

    /// <summary>
    /// Initializes a new <see cref="AvailabilityProjection"/> for a resource.
    /// </summary>
    /// <param name="resourceId">Identifier of the resource.</param>
    /// <param name="openIntervals">Resolved bookable UTC intervals for the resource.</param>
    public AvailabilityProjection(Guid resourceId, IReadOnlyList<TimeInterval> openIntervals)
    {
        ResourceId = resourceId;
        OpenIntervals = openIntervals ?? throw new ArgumentNullException(nameof(openIntervals));
    }

    /// <summary>A resource with no open availability at all (e.g. fully blacked out).</summary>
    public static AvailabilityProjection Closed(Guid resourceId) =>
        new(resourceId, Array.Empty<TimeInterval>());
}
