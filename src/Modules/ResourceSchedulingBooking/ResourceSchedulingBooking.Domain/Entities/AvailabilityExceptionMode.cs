namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>Whether a dated <see cref="AvailabilityException"/> opens or closes the resource for its interval.</summary>
public enum AvailabilityExceptionMode
{
    Closed = 0,
    Open = 1,
}
