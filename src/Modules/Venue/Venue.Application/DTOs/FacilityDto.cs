using AstraFlow.Mapper;
using Venue.Application.Mapping;

namespace Venue.Application.DTOs;

/// <summary>
/// Read-model DTO for Facility showcase entities with collection mapping projections via AstraFlow 2.4.7.
/// </summary>
public class FacilityDto
{
    /// <summary>Gets or sets the unique facility identifier.</summary>
    [AstraValueConverter(typeof(CourtMaps), nameof(CourtMaps.IdentityGuid))]
    public Guid Id { get; set; }

    /// <summary>Gets or sets the unique facility code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name of the facility.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional facility description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the projected list of facility amenities.</summary>
    public List<string> Amenities { get; set; } = new();

    /// <summary>Gets or sets the projected list of courts belonging to the facility.</summary>
    public List<CourtDto> Courts { get; set; } = new();
}
