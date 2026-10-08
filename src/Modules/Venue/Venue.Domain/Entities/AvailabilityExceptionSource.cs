namespace Venue.Domain.Entities;

/// <summary>Who/what created an <see cref="AvailabilityException"/>.</summary>
/// <summary>
/// Represents the AvailabilityExceptionSource type.
/// </summary>
public enum AvailabilityExceptionSource
{
    /// <summary>Entered directly by an operator via <c>CreateAvailabilityExceptionCommand</c>.</summary>
    Manual = 0,

    /// <summary>Reserved for a future automated source (e.g. a holiday-calendar sync). Not produced by Slice B.</summary>
    System = 1,
}
