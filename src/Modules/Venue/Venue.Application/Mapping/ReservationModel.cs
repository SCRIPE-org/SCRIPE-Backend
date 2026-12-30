using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.Reservation"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class ReservationModel
{
    /// <summary>Gets or sets the encrypted reservation identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the human-readable reservation number.</summary>
    public string ReservationNumber { get; set; } = string.Empty;

    /// <summary>Gets or sets the reservation lifecycle status.</summary>
    public ReservationStatus Status { get; set; }

    /// <summary>Gets or sets the encrypted schedulable resource identifier.</summary>
    public string ResourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets the requested reservation start timestamp in UTC.</summary>
    public DateTime RequestedStartUtc { get; set; }

    /// <summary>Gets or sets the requested reservation end timestamp in UTC.</summary>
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
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    public DateTime? ModifiedAt { get; set; }
}
