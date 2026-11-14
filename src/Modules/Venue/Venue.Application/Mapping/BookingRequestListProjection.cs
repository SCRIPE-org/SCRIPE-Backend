using AstraFlow.Mapper;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.BookingRequest"/>.
/// </summary>
public class BookingRequestListProjection
{
    public string Id { get; set; } = string.Empty;
    public string ReservationId { get; set; } = string.Empty;

    [AstraValueConverter(typeof(BookingRequestMaps), nameof(BookingRequestMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}
