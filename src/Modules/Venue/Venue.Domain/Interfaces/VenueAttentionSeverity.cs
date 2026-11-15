namespace Venue.Domain.Interfaces;

/// <summary>
/// Operational urgency classification for venue attention signals.
/// </summary>
public enum VenueAttentionSeverity
{
    /// <summary>Configuration or schedule readiness warning requiring operator follow-up.</summary>
    Warning = 1,

    /// <summary>High-urgency overlap affecting live confirmed or held allocations.</summary>
    High = 2,
}
