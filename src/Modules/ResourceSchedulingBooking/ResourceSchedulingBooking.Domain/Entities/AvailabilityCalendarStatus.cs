namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>Lifecycle status of an <see cref="AvailabilityCalendar"/> — the base-truth layer of Architecture Map §7's precedence chain.</summary>
public enum AvailabilityCalendarStatus
{
    Draft = 0,
    Active = 1,
    Archived = 2,
}
