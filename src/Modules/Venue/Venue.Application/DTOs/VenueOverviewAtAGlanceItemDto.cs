namespace Venue.Application.DTOs;

/// <summary>
/// Status-grouped reservation summary item for the venue overview at-a-glance breakdown.
/// </summary>
public sealed record VenueOverviewAtAGlanceItemDto(string Status, int Count);
