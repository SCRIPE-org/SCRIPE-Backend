using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.AvailabilityException"/>.
/// </summary>
public class AvailabilityExceptionProjection
{
    public string Id { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityDateTime)
    )]
    public DateTime StartUtc { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityDateTime)
    )]
    public DateTime EndUtc { get; set; }

    public string TimeZoneId { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityMode)
    )]
    public AvailabilityExceptionMode Mode { get; set; }

    public string Reason { get; set; } = string.Empty;
    public int Priority { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentitySource)
    )]
    public AvailabilityExceptionSource Source { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}
