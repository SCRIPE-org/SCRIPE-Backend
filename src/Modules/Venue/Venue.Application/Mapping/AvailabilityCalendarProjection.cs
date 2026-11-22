using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.AvailabilityCalendar"/>.
/// </summary>
public class AvailabilityCalendarProjection
{
    /// <summary>Encrypted availability calendar identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Encrypted owning schedulable resource identifier.</summary>
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>IANA timezone identifier used to evaluate local weekly windows.</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>UTC effective start timestamp of the calendar.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityDateTime)
    )]
    public DateTime EffectiveFrom { get; set; }

    /// <summary>Optional UTC effective end timestamp of the calendar.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityNullableDateTime)
    )]
    public DateTime? EffectiveTo { get; set; }

    /// <summary>Lifecycle status of the availability calendar.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityStatus)
    )]
    public AvailabilityCalendarStatus Status { get; set; }

    /// <summary>Ordered recurring weekly opening windows.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityWindows)
    )]
    public IReadOnlyList<AvailabilityWindowResponse> Windows { get; set; } = [];

    /// <summary>Monotonic domain concurrency version counter.</summary>
    public long Version { get; set; }

    /// <summary>UTC timestamp when the calendar was created.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    /// <summary>Optional UTC timestamp when the calendar was last modified.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Base64-encoded optimistic concurrency row version token.</summary>
    public string? RowVersionBase64 { get; set; }
}
