using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.BookingHold"/>.
/// </summary>
public class BookingHoldListProjection
{
    /// <summary>Gets or sets the encrypted booking hold identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted reservation identifier.</summary>
    public string ReservationId { get; set; } = string.Empty;

    /// <summary>Gets or sets the booking hold status.</summary>
    [AstraValueConverter(typeof(BookingHoldMaps), nameof(BookingHoldMaps.IdentityStatus))]
    public BookingHoldStatus Status { get; set; }

    /// <summary>Gets or sets the hold expiration timestamp in UTC.</summary>
    [AstraValueConverter(typeof(BookingHoldMaps), nameof(BookingHoldMaps.IdentityDateTime))]
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(BookingHoldMaps), nameof(BookingHoldMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}
