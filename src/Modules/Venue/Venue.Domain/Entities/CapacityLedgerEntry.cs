using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// Append-only audit trail of every capacity mutation (Decision Register D-08/D-24) — never
/// updated after insert, never deleted. Distinct from <see cref="ResourceCapacityBucket"/> (the
/// mutable CAS record): this is the durable "what happened and why" ledger a
/// <see cref="ResourceCapacityBucket"/>'s current value can always be re-derived from.
/// </summary>
public class CapacityLedgerEntry : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the affected resource (ordinary FK, no navigation back).</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Same-module reference to the Reservation that caused this entry (ordinary FK, no navigation back).</summary>
    public Guid ReservationId { get; set; }

    /// <summary>Same-module reference to the BookingHold that caused this entry, when applicable (ordinary FK, no navigation back).</summary>
    public Guid? BookingHoldId { get; set; }

    /// <summary>The bucket this entry applies to — matches a <see cref="ResourceCapacityBucket.BucketStartUtc"/> this entry contributed to.</summary>
    public DateTime BucketStartUtc { get; set; }

    /// <summary>Signed change in consumed quantity this entry represents (positive on hold creation).</summary>
    public int DeltaQuantity { get; set; }

    /// <summary>Lifecycle reason explaining why this capacity delta was appended.</summary>
    public CapacityLedgerEntryReason Reason { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
