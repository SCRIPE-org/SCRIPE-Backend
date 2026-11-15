namespace Venue.Domain.Availability;

/// <summary>The resolved open/closed answer produced by <see cref="AvailabilityPrecedenceResolver"/>.</summary>
public enum AvailabilityDecision
{
    /// <summary>The resource is closed during the evaluated interval.</summary>
    Closed = 0,

    /// <summary>The resource is open for scheduling during the evaluated interval.</summary>
    Open = 1,
}
