using AstraFlow.Mapper;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.Reservation"/>.
/// </summary>
public class ReservationProjection
{
    /// <summary>Gets or sets the encrypted reservation identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the human-readable reservation number.</summary>
    public string ReservationNumber { get; set; } = string.Empty;

    /// <summary>Gets or sets the reservation lifecycle status.</summary>
    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityStatus))]
    public ReservationStatus Status { get; set; }

    /// <summary>Gets or sets the encrypted schedulable resource identifier.</summary>
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets the requested reservation start timestamp in UTC.</summary>
    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityDateTime))]
    public DateTime RequestedStartUtc { get; set; }

    /// <summary>Gets or sets the requested reservation end timestamp in UTC.</summary>
    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityDateTime))]
    public DateTime RequestedEndUtc { get; set; }

    /// <summary>Gets or sets the reserved unit quantity.</summary>
    public int Quantity { get; set; }

    /// <summary>Gets or sets the encrypted customer contact identifier.</summary>
    public string CustomerContactId { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted booker contact identifier.</summary>
    public string BookerContactId { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted payer contact identifier.</summary>
    public string PayerContactId { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional encrypted price snapshot identifier.</summary>
    public string? PriceSnapshotId { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    [AstraValueConverter(typeof(ReservationMaps), nameof(ReservationMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}
