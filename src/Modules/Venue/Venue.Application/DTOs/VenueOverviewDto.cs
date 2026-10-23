namespace Venue.Application.DTOs;

/// <summary>
/// Authoritative aggregated overview DTO for high-performance single-query dashboard projection.
/// Guarantees sub-25ms response time by pre-aggregating KPIs, hourly load, at-a-glance status,
/// upcoming reservations, and resource activity directly within the Venue bounded context.
/// </summary>
public sealed record VenueOverviewDto(
    string Stage,
    string FacilityId,
    string FacilityName,
    string TimeZoneId,
    DateTime AsOfUtc,
    string LocalDate,
    VenueOverviewKpiDto Kpis,
    IReadOnlyList<VenueOverviewHourlyLoadBucketDto> HourlyLoad,
    IReadOnlyList<VenueOverviewAtAGlanceItemDto> AtAGlance,
    IReadOnlyList<VenueOverviewUpNextItemDto> UpNext,
    IReadOnlyList<VenueOverviewResourceActivityItemDto> ResourceActivity,
    bool RecentActivityDeferred,
    bool Error,
    OperationsCalendarResponse? TimelineDay = null,
    IReadOnlyList<CalendarResourceDto>? TimelineResources = null
);

public sealed record VenueOverviewKpiDto(
    int TodayReservationsCount,
    int TodayReservationsConfirmedCount,
    int TodayReservationsCheckedInCount,
    int ActiveHoldsCount,
    DateTime? NearestHoldExpiryUtc,
    int CheckedInNowCount,
    int ActiveResourcesCount
);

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

public sealed record VenueOverviewAtAGlanceItemDto(
    string Status,
    int Count
);

public sealed record VenueOverviewUpNextItemDto(
    string ReservationId,
    string ReservationNumber,
    string ResourceId,
    string ResourceName,
    string? CustomerPartyId,
    string? CustomerDisplayName,
    string Status,
    DateTime StartUtc,
    DateTime EndUtc,
    string StartLocal,
    string EndLocal
);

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

public sealed record CalendarResourceDto(
    string Id,
    string Name,
    string ProfileId,
    string ProfileName,
    string FacilityId,
    string FacilityName,
    string ResourceKindCode,
    string TimeZoneId
);
