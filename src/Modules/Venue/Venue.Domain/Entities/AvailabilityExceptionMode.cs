namespace Venue.Domain.Entities;

/// <summary>Whether a dated <see cref="AvailabilityException"/> opens or closes the resource for its interval.</summary>
public enum AvailabilityExceptionMode
{
    /// <summary>Closes the resource for bookings during the exception interval.</summary>
    Closed = 0,

    /// <summary>Opens the resource for bookings during the exception interval unless overridden by a block.</summary>
    Open = 1,
}
