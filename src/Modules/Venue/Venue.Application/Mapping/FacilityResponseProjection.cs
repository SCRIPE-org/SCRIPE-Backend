using AstraFlow.Mapper;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.Facility"/>.
/// </summary>
public class FacilityResponseProjection
{
    public string Id { get; set; } = string.Empty;
    public string VenueProfileId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    [AstraValueConverter(typeof(FacilityMaps), nameof(FacilityMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(FacilityMaps), nameof(FacilityMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }

    public string? VenueProfileName { get; set; }
    public string? RowVersionBase64 { get; set; }
}
