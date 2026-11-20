namespace Venue.Application.Mapping;

/// <summary>
/// Flat mapping bridge model for <see cref="Venue.Domain.Entities.FacilityModel"/>.
/// Directly inherits <see cref="object"/> for zero-allocation compile-time collection projection.
/// </summary>
public sealed class FacilityShowcaseMapModel
{
    /// <summary>Gets or sets the unique facility identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the unique facility code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name of the facility.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional facility description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the amenity labels offered by the facility.</summary>
    public List<string> Amenities { get; set; } = new();

    /// <summary>Gets or sets the flat court bridge models hosted in the facility.</summary>
    public List<CourtMapModel> Courts { get; set; } = new();
}
