using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.AvailabilityException"/>.
/// </summary>
public class AvailabilityExceptionListProjection
{
    /// <summary>Gets or sets the encrypted exception identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted schedulable resource identifier.</summary>
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets the exception start timestamp in UTC.</summary>
    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityDateTime)
    )]
    public DateTime StartUtc { get; set; }

    /// <summary>Gets or sets the exception end timestamp in UTC.</summary>
    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityDateTime)
    )]
    public DateTime EndUtc { get; set; }

    /// <summary>Gets or sets the exception mode.</summary>
    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityMode)
    )]
    public AvailabilityExceptionMode Mode { get; set; }

    /// <summary>Gets or sets the evaluation priority of the exception.</summary>
    public int Priority { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(
        typeof(AvailabilityExceptionMaps),
        nameof(AvailabilityExceptionMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}
