using AstraFlow.Mapper;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.Facility"/>.
/// </summary>
public class FacilityResponseProjection
{
    /// <summary>Gets or sets the encrypted facility identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted venue profile identifier.</summary>
    public string VenueProfileId { get; set; } = string.Empty;

    /// <summary>Gets or sets the facility code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the facility name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional facility description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(FacilityMaps), nameof(FacilityMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    [AstraValueConverter(typeof(FacilityMaps), nameof(FacilityMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Gets or sets the optional venue profile display name.</summary>
    public string? VenueProfileName { get; set; }

    /// <summary>Gets or sets the base64-encoded optimistic concurrency row version token.</summary>
    public string? RowVersionBase64 { get; set; }
}
