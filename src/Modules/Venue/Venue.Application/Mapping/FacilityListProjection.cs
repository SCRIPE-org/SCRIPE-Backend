using AstraFlow.Mapper;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.Facility"/>.
/// </summary>
public class FacilityListProjection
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

    /// <summary>Gets or sets the optional venue profile display name.</summary>
    public string? VenueProfileName { get; set; }
}
