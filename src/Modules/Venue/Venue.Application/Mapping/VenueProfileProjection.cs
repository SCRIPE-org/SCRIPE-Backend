using AstraFlow.Mapper;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.VenueProfile"/>.
/// </summary>
public class VenueProfileProjection
{
    /// <summary>Gets or sets the encrypted venue profile identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted site identifier.</summary>
    public string SiteId { get; set; } = string.Empty;

    /// <summary>Gets or sets the venue profile code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the venue profile name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional venue profile description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets a value indicating whether the venue profile is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(VenueProfileMaps), nameof(VenueProfileMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    [AstraValueConverter(
        typeof(VenueProfileMaps),
        nameof(VenueProfileMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Gets or sets the optional site display name.</summary>
    public string? SiteName { get; set; }

    /// <summary>Gets or sets a value indicating whether guest experience features are enabled.</summary>
    public bool EnableGuestExperience { get; set; }

    /// <summary>Gets or sets a value indicating whether cancellation is exposed to guests.</summary>
    public bool ExposeCancellationToGuests { get; set; }

    /// <summary>Gets or sets the base64-encoded optimistic concurrency row version token.</summary>
    public string? RowVersionBase64 { get; set; }
}
