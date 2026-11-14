using AstraFlow.Mapper;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.VenueProfile"/>.
/// </summary>
public class VenueProfileProjection
{
    public string Id { get; set; } = string.Empty;
    public string SiteId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(VenueProfileMaps), nameof(VenueProfileMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(VenueProfileMaps), nameof(VenueProfileMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }

    public string? SiteName { get; set; }
    public bool EnableGuestExperience { get; set; }
    public bool ExposeCancellationToGuests { get; set; }
    public string? RowVersionBase64 { get; set; }
}
