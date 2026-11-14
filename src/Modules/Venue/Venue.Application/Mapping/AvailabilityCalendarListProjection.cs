using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.AvailabilityCalendar"/>.
/// </summary>
public class AvailabilityCalendarListProjection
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
        nameof(AvailabilityCalendarMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}
