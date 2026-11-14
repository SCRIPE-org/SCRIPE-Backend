using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.SchedulableResource"/>.
/// </summary>
public class SchedulableResourceListProjection
{
    public string Id { get; set; } = string.Empty;
    public string FacilityResourceProfileId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsComposite { get; set; }

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityPublicationStatus)
    )]
    public PublicationStatus PublicationStatus { get; set; }

    [AstraValueConverter(
        typeof(SchedulableResourceMaps),
        nameof(SchedulableResourceMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    public string? ImageUrl { get; set; }
}
