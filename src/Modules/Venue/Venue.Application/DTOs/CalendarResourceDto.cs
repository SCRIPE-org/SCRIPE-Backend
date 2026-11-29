namespace Venue.Application.DTOs;

/// <summary>
/// Schedulable resource metadata item formatted for the venue availability calendar view.
/// </summary>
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
