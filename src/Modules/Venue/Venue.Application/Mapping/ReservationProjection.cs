using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.Reservation"/>.
/// </summary>
public class ReservationProjection
{
    public string Id { get; set; } = string.Empty;
    public string ReservationNumber { get; set; } = string.Empty;

    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityStatus))]
    public ReservationStatus Status { get; set; }

    public string ResourceId { get; set; } = string.Empty;

    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityDateTime))]
    public DateTime RequestedStartUtc { get; set; }

    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityDateTime))]
    public DateTime RequestedEndUtc { get; set; }

    public int Quantity { get; set; }
    public string CustomerPartyId { get; set; } = string.Empty;
    public string BookerPartyId { get; set; } = string.Empty;
    public string PayerPartyId { get; set; } = string.Empty;
    public string? PriceSnapshotId { get; set; }

    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}
