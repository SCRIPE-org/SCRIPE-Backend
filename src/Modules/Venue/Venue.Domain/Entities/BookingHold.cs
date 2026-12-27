using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// The T03/T04 hold satellite (<c>CreateHoldCommand</c>) — the narrow record of "this Reservation's
/// atomic allocation was committed and expires at this instant unless converted" (Decision
/// Register D-01/D-22/D-24). References <see cref="Reservation"/> and <see cref="BookingRequest"/>
/// by id only; it does not own resource/interval/contact data, which stays on
/// <see cref="Reservation"/>.
///
/// <see cref="IdempotencyKey"/> duplicates the value already protected by
/// <see cref="BookingIdempotencyRecord"/> (D-09) — it is carried here too because the future
/// hold-expiry job (not built by this work package) needs a CAS-on-status guard keyed directly off
/// the hold row itself ("WHERE Status = 'Active'" per D-24), independent of the generic
/// idempotency store.
/// </summary>
public class BookingHold : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the owning Reservation (ordinary FK, no navigation back).</summary>
    public Guid ReservationId { get; set; }

    /// <summary>
    /// Same-module reference to the BookingRequest this hold was created from (ordinary FK, no
    /// navigation back). Nullable: T04's walk-in fast path (Decision Register D-01 — "Draft →
    /// Held, same as T03") creates a hold directly from a Draft reservation with no BookingRequest
    /// ever written, since T02 was skipped entirely. Null here means exactly that — not a data gap.
    /// </summary>
    public Guid? BookingRequestId { get; set; }

    /// <summary>The caller-supplied idempotency token this hold was created under. Unique per tenant (D-09/§5.4).</summary>
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>Current lifecycle status of this hold (Active, Converted, Released, or Expired).</summary>
    public BookingHoldStatus Status { get; set; } = BookingHoldStatus.Active;

    /// <summary>UTC instant this hold lapses if not converted. The (future) hold-expiry job's CAS target alongside <see cref="Status"/>.</summary>
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
