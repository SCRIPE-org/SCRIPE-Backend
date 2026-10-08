namespace Venue.Domain.Entities;

/// <summary>Whether a dated <see cref="AvailabilityException"/> opens or closes the resource for its interval.</summary>
/// <summary>
/// Represents the AvailabilityExceptionMode type.
/// </summary>
public enum AvailabilityExceptionMode
{
    Closed = 0,
    Open = 1,
}
