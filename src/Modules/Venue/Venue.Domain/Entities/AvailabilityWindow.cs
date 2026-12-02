using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// One recurring weekly opening window under an <see cref="AvailabilityCalendar"/> — e.g.
/// "Monday 09:00–17:00". Multiple windows may exist for the same <see cref="DayOfWeek"/> (e.g. a
/// morning and an evening slot); a window does not cross local midnight — a venue open past
/// midnight is modelled as two windows (one ending 23:59:59/24:00 boundary, one starting 00:00 on
/// the next day).
/// </summary>
public class AvailabilityWindow : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the governed resource, denormalized from <see cref="AvailabilityCalendarId"/> for direct querying.</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Foreign key of the parent <see cref="AvailabilityCalendar"/>.</summary>
    public Guid AvailabilityCalendarId { get; set; }

    /// <summary>Navigation property to the owning <see cref="AvailabilityCalendar"/>.</summary>
    public virtual AvailabilityCalendar? AvailabilityCalendarNavigation { get; set; }

    /// <summary>Local day of the week on which this recurring window applies.</summary>
    public DayOfWeek DayOfWeek { get; set; }

    /// <summary>Local wall-clock start time, in the owning calendar's <see cref="AvailabilityCalendar.TimeZoneId"/>.</summary>
    public TimeOnly StartLocal { get; set; }

    /// <summary>Local wall-clock end time. Must be strictly after <see cref="StartLocal"/> (no cross-midnight window).</summary>
    public TimeOnly EndLocal { get; set; }

    /// <summary>Optional capacity override for this specific window; null means the resource's own CapacityPolicy applies.</summary>
    public int? CapacityOverride { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
