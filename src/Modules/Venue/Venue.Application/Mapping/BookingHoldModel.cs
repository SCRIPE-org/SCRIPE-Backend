using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.BookingHold"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class BookingHoldModel
{
    public string Id { get; set; } = string.Empty;
    public string ReservationId { get; set; } = string.Empty;
    public string? BookingRequestId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public BookingHoldStatus Status { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}
