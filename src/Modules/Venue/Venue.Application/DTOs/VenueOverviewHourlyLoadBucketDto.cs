namespace Venue.Application.DTOs;

/// <summary>
/// Hourly booking load breakdown bucket for the venue executive overview timeline.
/// </summary>
public sealed record VenueOverviewHourlyLoadBucketDto(
    int Hour,
    string Label,
    int Held,
    int Confirmed,
    int CheckedIn,
    int Completed,
    int Other,
    int Total
);
