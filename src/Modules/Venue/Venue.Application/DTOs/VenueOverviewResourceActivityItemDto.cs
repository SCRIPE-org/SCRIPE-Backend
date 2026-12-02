namespace Venue.Application.DTOs;

/// <summary>
/// Current live status and active reservation summary for a single schedulable resource.
/// </summary>
public sealed record VenueOverviewResourceActivityItemDto(
    string ResourceId,
    string ResourceName,
    string FacilityId,
    string StatusLabel,
    DateTime? CurrentOrNextEndUtc,
    DateTime? CurrentOrNextStartUtc,
    string? ActiveReservationId,
    string? ReservationNumber = null,
    string? CustomerDisplayName = null
);
