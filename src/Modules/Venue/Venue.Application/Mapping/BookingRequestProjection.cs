using AstraFlow.Mapper;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.BookingRequest"/>.
/// </summary>
public class BookingRequestProjection
{
    /// <summary>Gets or sets the encrypted booking request identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted reservation identifier.</summary>
    public string ReservationId { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(BookingRequestMaps), nameof(BookingRequestMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    [AstraValueConverter(
        typeof(BookingRequestMaps),
        nameof(BookingRequestMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}
