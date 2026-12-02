using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.AvailabilityCalendar"/>.
/// </summary>
public class AvailabilityCalendarListProjection
{
    /// <summary>Gets or sets the encrypted calendar identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted schedulable resource identifier.</summary>
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets the IANA time zone identifier.</summary>
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC date from which the calendar takes effect.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityDateTime)
    )]
    public DateTime EffectiveFrom { get; set; }

    /// <summary>Gets or sets the optional UTC date on which the calendar ends.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityNullableDateTime)
    )]
    public DateTime? EffectiveTo { get; set; }

    /// <summary>Gets or sets the calendar lifecycle status.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityStatus)
    )]
    public AvailabilityCalendarStatus Status { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(
        typeof(AvailabilityCalendarMaps),
        nameof(AvailabilityCalendarMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}
