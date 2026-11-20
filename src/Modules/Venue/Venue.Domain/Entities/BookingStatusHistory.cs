using Core.Domain.Abstractions;

namespace Venue.Domain.Entities;

/// <summary>
/// Append-only transition audit row — one per <see cref="Reservation"/> state change (Decision
/// Register D-01: "Every transition writes a BookingStatusHistory row (old, new, actor, reason,
/// correlation id, timestamp). History is append-only."). Never updated after insert.
/// </summary>
public class BookingStatusHistory : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the Reservation that transitioned (ordinary FK, no navigation back).</summary>
    public Guid ReservationId { get; set; }

    /// <summary>Null only for T01 (creation — there is no prior status).</summary>
    public ReservationStatus? FromStatus { get; set; }

    /// <summary>Target reservation status entered by this transition.</summary>
    public ReservationStatus ToStatus { get; set; }

    /// <summary>The Decision Register D-01 transition code, e.g. "T01", "T03" — kept as a stable, human-traceable label independent of the enum's own naming.</summary>
    public string TransitionCode { get; set; } = string.Empty;

    /// <summary>The acting admin/operator, from <c>ICurrentUser.Id</c> at the time of the transition. Null for system-driven and guest transitions.</summary>
    public Guid? ActorId { get; set; }

    /// <summary>Classification of the transitioning actor: "Staff" (Identity user), "System" (background worker), or "Guest" (unauthenticated portal).</summary>
    public string? ActorType { get; set; }

    /// <summary>When <see cref="ActorType"/> is "Guest", the specific <see cref="GuestReservationAccess"/> ID used to perform the action.</summary>
    public Guid? GuestAccessId { get; set; }

    /// <summary>Operator-facing reason, required only for the transitions D-01 marks as requiring one; optional here at the column level.</summary>
    public string? Reason { get; set; }

    /// <summary>Correlates every row/event produced by the single command invocation that caused this transition (D-17 event envelope shape).</summary>
    public Guid CorrelationId { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
