namespace Venue.Domain.Availability;

/// <summary>The resolved open/closed answer produced by <see cref="AvailabilityPrecedenceResolver"/>.</summary>
/// <summary>
/// Represents the AvailabilityDecision type.
/// </summary>
public enum AvailabilityDecision
{
    Closed = 0,
    Open = 1,
}
