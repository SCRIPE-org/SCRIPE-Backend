using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.BookingHold"/>.
/// </summary>
public class BookingHoldProjection
{
    public string Id { get; set; } = string.Empty;
    public string ReservationId { get; set; } = string.Empty;
    public string? BookingRequestId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;

    [AstraValueConverter(typeof(BookingHoldMaps), nameof(BookingHoldMaps.IdentityStatus))]
    public BookingHoldStatus Status { get; set; }

    [AstraValueConverter(typeof(BookingHoldMaps), nameof(BookingHoldMaps.IdentityDateTime))]
    public DateTime ExpiresAtUtc { get; set; }

    [AstraValueConverter(typeof(BookingHoldMaps), nameof(BookingHoldMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(BookingHoldMaps), nameof(BookingHoldMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}
