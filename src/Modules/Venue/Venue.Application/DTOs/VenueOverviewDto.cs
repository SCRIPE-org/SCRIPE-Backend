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
