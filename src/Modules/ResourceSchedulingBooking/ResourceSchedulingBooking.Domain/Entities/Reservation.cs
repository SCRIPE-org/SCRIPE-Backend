using Core.Domain.Abstractions;

namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>
/// The single Reservation row for a booking's entire lifecycle (Decision Register, 2026-08-07
/// changelog entry): created once at T01 (<c>CreateBookingDraftCommand</c>, status
/// <see cref="ReservationStatus.Draft"/>) and carried through every subsequent
/// <see cref="ReservationStatus"/> transition by updating this same row — never recreated.
/// <see cref="BookingRequest"/> and <see cref="BookingHold"/> are narrower satellite tables that
/// reference this row by id; they do not compete with it for lifecycle ownership.
///
/// Customer/booker/payer are cross-module Party ids (Semantic Separations §4.1) — validated via
/// <c>IPartyReader</c> at write time, never FK'd (no cross-module EF navigation/FK, `AGENTS.md` §6.1).
/// <see cref="ResourceId"/> is a same-module ordinary FK to <see cref="SchedulableResource"/>.
/// </summary>
public class Reservation : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Operator/customer-facing human-readable identifier. Unique per tenant.</summary>
    public string ReservationNumber { get; set; } = null!;

    public ReservationStatus Status { get; set; } = ReservationStatus.Draft;

    /// <summary>Same-module reference to the resource being booked (ordinary FK, no navigation back).</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Half-open UTC interval start requested by the customer (before any setup buffer).</summary>
    public DateTime RequestedStartUtc { get; set; }

    /// <summary>Half-open UTC interval end requested by the customer (before any cleanup buffer).</summary>
    public DateTime RequestedEndUtc { get; set; }

    /// <summary>Units of the resource's capacity this reservation consumes (e.g. 1 for an exclusive court, N for a shared-capacity class). Must be &gt;= 1.</summary>
    public int Quantity { get; set; } = 1;

    /// <summary>Cross-module Party id (fail-closed validated via IPartyReader) — who the booking is for.</summary>
    public Guid CustomerPartyId { get; set; }

    /// <summary>Cross-module Party id — who made the booking. Defaults to the customer when not distinct.</summary>
    public Guid BookerPartyId { get; set; }

    /// <summary>Cross-module Party id — who is financially responsible. Defaults to the customer when not distinct.</summary>
    public Guid PayerPartyId { get; set; }

    /// <summary>
    /// Explicit, deliberately unwired slot for a future immutable CatalogPricing price snapshot
    /// reference (Decision Register D-19/D-23). Nullable and untouched by this work package's
    /// commands (T01-T04 never set it) — present only so the T06 Confirm work package can add the
    /// snapshot-binding logic without an additive-but-disruptive schema change to this row. Holds
    /// the snapshot's own id (cross-module id, no FK) once a future ConfirmReservationCommand
    /// binds one.
    /// </summary>
    public Guid? PriceSnapshotId { get; set; }
}
