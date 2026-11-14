using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.Reservation"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class ReservationModel
{
    public string Id { get; set; } = string.Empty;
    public string ReservationNumber { get; set; } = string.Empty;
    public ReservationStatus Status { get; set; }
    public string ResourceId { get; set; } = string.Empty;
    public DateTime RequestedStartUtc { get; set; }
    public DateTime RequestedEndUtc { get; set; }
    public int Quantity { get; set; }
    public string CustomerPartyId { get; set; } = string.Empty;
    public string BookerPartyId { get; set; } = string.Empty;
    public string PayerPartyId { get; set; } = string.Empty;
    public string? PriceSnapshotId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}
