using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.BookingHold"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class BookingHoldModel
{
    /// <summary>Gets or sets the encrypted booking hold identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted reservation identifier.</summary>
    public string ReservationId { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional encrypted booking request identifier.</summary>
    public string? BookingRequestId { get; set; }

    /// <summary>Gets or sets the idempotency key associated with the hold.</summary>
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the booking hold status.</summary>
    public BookingHoldStatus Status { get; set; }

    /// <summary>Gets or sets the hold expiration timestamp in UTC.</summary>
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    public DateTime? ModifiedAt { get; set; }
}
