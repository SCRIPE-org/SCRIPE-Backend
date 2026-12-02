namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.Facility"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class FacilityResponseModel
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
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Gets or sets the optional venue profile display name.</summary>
    public string? VenueProfileName { get; set; }

    /// <summary>Gets or sets the base64-encoded optimistic concurrency row version token.</summary>
    public string? RowVersionBase64 { get; set; }
}
