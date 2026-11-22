namespace Venue.Application.DTOs;

/// <summary>
/// Aggregate key performance indicators for the venue executive overview dashboard.
/// </summary>
public sealed record VenueOverviewKpiDto(
    int TodayReservationsCount,
    int TodayReservationsConfirmedCount,
    int TodayReservationsCheckedInCount,
    int ActiveHoldsCount,
    DateTime? NearestHoldExpiryUtc,
    int CheckedInNowCount,
    int ActiveResourcesCount
);
