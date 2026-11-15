using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.SchedulableResource"/>.
/// </summary>
public class SchedulableResourceListProjection
{
    /// <summary>Gets or sets the encrypted schedulable resource identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted facility resource profile identifier.</summary>
    public string FacilityResourceProfileId { get; set; } = string.Empty;

    /// <summary>Gets or sets the schedulable resource name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional resource description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets a value indicating whether the resource is composite.</summary>
    public bool IsComposite { get; set; }

    /// <summary>Gets or sets the publication lifecycle status.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityPublicationStatus)
    )]
    public PublicationStatus PublicationStatus { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional resource image URL.</summary>
    public string? ImageUrl { get; set; }
}
