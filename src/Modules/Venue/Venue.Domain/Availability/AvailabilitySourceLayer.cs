namespace Venue.Domain.Availability;

/// <summary>Which layer of Architecture Map §7's precedence chain decided the final answer.</summary>
/// <summary>
/// Represents the AvailabilitySourceLayer type.
/// </summary>
public enum AvailabilitySourceLayer
{
    BaseCalendar = 0,
    Exception = 1,
    Blackout = 2,
    Maintenance = 3,
}
