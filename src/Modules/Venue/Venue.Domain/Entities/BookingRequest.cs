using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// Pre-allocation intent (T02, <c>RequestBookingCommand</c>) — the formal record that a
/// <see cref="Reservation"/> in <see cref="ReservationStatus.Draft"/> was submitted as a real
/// booking request. A narrow satellite: it does not duplicate the resource/interval/contact data
/// already on <see cref="Reservation"/> (Decision Register, 2026-08-07 changelog entry), it only
/// marks that the T02 transition happened and anchors <see cref="BookingStatusHistory"/> /
/// <see cref="BookingHold"/> rows that reference this stage.
/// </summary>
public class BookingRequest : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the Reservation this request stage belongs to (ordinary FK, no navigation back).</summary>
    public Guid ReservationId { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
