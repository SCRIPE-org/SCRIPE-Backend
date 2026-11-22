namespace Venue.Domain.Availability;

/// <summary>Which layer of Architecture Map §7's precedence chain decided the final answer.</summary>
public enum AvailabilitySourceLayer
{
    /// <summary>Base recurring weekly schedule from the active <see cref="Entities.AvailabilityCalendar"/>.</summary>
    BaseCalendar = 0,

    /// <summary>Dated open/closed override from an <see cref="Entities.AvailabilityException"/>.</summary>
    Exception = 1,

    /// <summary>Operational or hard safety closure from a <see cref="Entities.Blackout"/>.</summary>
    Blackout = 2,

    /// <summary>Maintenance closure from a <see cref="Entities.MaintenanceBlock"/>.</summary>
    Maintenance = 3,
}
