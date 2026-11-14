using AstraFlow.Mapper;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.Facility"/>.
/// </summary>
public class FacilityListProjection
{
    public string Id { get; set; } = string.Empty;
    public string VenueProfileId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    [AstraValueConverter(typeof(FacilityMaps), nameof(FacilityMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    public string? VenueProfileName { get; set; }
}
