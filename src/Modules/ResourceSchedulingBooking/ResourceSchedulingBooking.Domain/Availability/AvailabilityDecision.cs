namespace ResourceSchedulingBooking.Domain.Availability;

/// <summary>The resolved open/closed answer produced by <see cref="AvailabilityPrecedenceResolver"/>.</summary>
public enum AvailabilityDecision
{
    Closed = 0,
    Open = 1,
}
