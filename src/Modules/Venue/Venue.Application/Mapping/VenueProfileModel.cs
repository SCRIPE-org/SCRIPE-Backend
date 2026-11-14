namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.VenueProfile"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class VenueProfileModel
{
    public string Id { get; set; } = string.Empty;
    public string SiteId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public string? SiteName { get; set; }
    public bool EnableGuestExperience { get; set; }
    public bool ExposeCancellationToGuests { get; set; }
    public string? RowVersionBase64 { get; set; }
}
