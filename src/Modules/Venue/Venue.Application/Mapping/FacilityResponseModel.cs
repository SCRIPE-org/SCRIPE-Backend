namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.Facility"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class FacilityResponseModel
{
    public string Id { get; set; } = string.Empty;
    public string VenueProfileId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public string? VenueProfileName { get; set; }
    public string? RowVersionBase64 { get; set; }
}
