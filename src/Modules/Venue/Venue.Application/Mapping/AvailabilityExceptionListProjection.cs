using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.AvailabilityException"/>.
/// </summary>
public class AvailabilityExceptionListProjection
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

    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityMode)
    )]
    public AvailabilityExceptionMode Mode { get; set; }

    public int Priority { get; set; }

    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}
