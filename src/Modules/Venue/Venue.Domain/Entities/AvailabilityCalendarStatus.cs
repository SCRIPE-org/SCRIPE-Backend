namespace Venue.Domain.Entities;

/// <summary>Lifecycle status of an <see cref="AvailabilityCalendar"/> — the base-truth layer of Architecture Map §7's precedence chain.</summary>
public enum AvailabilityCalendarStatus
{
    /// <summary>Work-in-progress calendar not yet governing live availability.</summary>
    Draft = 0,

    /// <summary>Published calendar actively governing base availability for its effective range.</summary>
    Active = 1,

    /// <summary>Superseded or retired calendar retained for historical auditability.</summary>
    Archived = 2,
}
