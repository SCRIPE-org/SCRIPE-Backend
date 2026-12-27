namespace Venue.Application.DTOs;

/// <summary>
/// Upcoming reservation entry displayed in the venue overview schedule queue.
/// </summary>
public sealed record VenueOverviewUpNextItemDto(
    string ReservationId,
    string ReservationNumber,
    string ResourceId,
    string ResourceName,
    string? CustomerContactId,
    string? CustomerDisplayName,
    string Status,
    DateTime StartUtc,
    DateTime EndUtc,
    string StartLocal,
    string EndLocal
);
