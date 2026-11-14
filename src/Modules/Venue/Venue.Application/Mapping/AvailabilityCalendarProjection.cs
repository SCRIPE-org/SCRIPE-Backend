using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.AvailabilityCalendar"/>.
/// </summary>
public class AvailabilityCalendarProjection
{
    public string Id { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public string TimeZoneId { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityDateTime)
    )]
    public DateTime EffectiveFrom { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityNullableDateTime)
    )]
    public DateTime? EffectiveTo { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityStatus)
    )]
    public AvailabilityCalendarStatus Status { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityWindows)
    )]
    public IReadOnlyList<AvailabilityWindowResponse> Windows { get; set; } = [];

    public long Version { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}
