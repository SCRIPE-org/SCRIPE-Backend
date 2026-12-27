using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Domain.Primitives;

namespace Venue.Domain.Entities;

/// <summary>
/// The single Reservation row for a booking's entire lifecycle (Decision Register, 2026-08-07
/// changelog entry): created once at T01 (<c>CreateBookingDraftCommand</c>, status
/// <see cref="ReservationStatus.Draft"/>) and carried through every subsequent
/// <see cref="ReservationStatus"/> transition by updating this same row — never recreated.
/// <see cref="BookingRequest"/> and <see cref="BookingHold"/> are narrower satellite tables that
/// reference this row by id; they do not compete with it for lifecycle ownership.
///
/// Customer/booker/payer are cross-module Contact ids (Semantic Separations §4.1) — validated via
/// <c>IContactReader</c> at write time, never FK'd (no cross-module EF navigation/FK, `AGENTS.md` §6.1).
/// <see cref="ResourceId"/> is a same-module ordinary FK to <see cref="SchedulableResource"/>.
/// </summary>
public partial class Reservation : AggregateRoot<Guid>, ITenantAwareEntity
{
    /// <summary>Owning tenant identifier.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Operator/customer-facing human-readable identifier. Unique per tenant.</summary>
    public string ReservationNumber { get; set; } = string.Empty;

    /// <summary>
    /// The lifecycle state. Settable only through <see cref="TransitionTo"/> (VEN-05) — the private
    /// setter is what makes the guard unavoidable rather than merely available. EF Core materialises
    /// the column through it by convention, and the CAS UPDATEs in <c>ReservationRepository</c> reach
    /// the column through SQL rather than this property, so neither needs it public.
    /// </summary>
    public ReservationStatus Status { get; private set; } = ReservationStatus.Draft;

    /// <summary>Same-module reference to the resource being booked (ordinary FK, no navigation back).</summary>
    public Guid ResourceId { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [System.ComponentModel.DataAnnotations.Timestamp]
    public byte[] RowVersion { get; set; } = [];

    /// <summary>Half-open UTC interval start requested by the customer (before any setup buffer).</summary>
    public DateTime RequestedStartUtc { get; set; }

    /// <summary>Half-open UTC interval end requested by the customer (before any cleanup buffer).</summary>
    public DateTime RequestedEndUtc { get; set; }

    /// <summary>Units of the resource's capacity this reservation consumes (e.g. 1 for an exclusive court, N for a shared-capacity class). Must be &gt;= 1.</summary>
    public int Quantity { get; set; } = 1;

    /// <summary>Cross-module Contact id (fail-closed validated via IContactReader) — who the booking is for.</summary>
    public Guid CustomerContactId { get; set; }

    /// <summary>Cross-module Contact id — who made the booking. Defaults to the customer when not distinct.</summary>
    public Guid BookerContactId { get; set; }

    /// <summary>Cross-module Contact id — who is financially responsible. Defaults to the customer when not distinct.</summary>
    public Guid PayerContactId { get; set; }

    /// <summary>
    /// Explicit, deliberately unwired slot for a future immutable CatalogPricing price snapshot
    /// reference (Decision Register D-19/D-23). Nullable and untouched by this work package's
    /// commands (T01-T04 never set it) — present only so the T06 Confirm work package can add the
    /// snapshot-binding logic without an additive-but-disruptive schema change to this row. Holds
    /// the snapshot's own id (cross-module id, no FK) once a future ConfirmReservationCommand
    /// binds one.
    /// </summary>
    public Guid? PriceSnapshotId { get; set; }

    /// <summary>Authoritative commercial settlement mode resolved upon reservation confirmation.</summary>
    public CommercialSettlementMode SettlementMode { get; set; } =
        CommercialSettlementMode.NativeFinance;

    /// <summary>External settlement confirmation state when <see cref="SettlementMode"/> is <see cref="CommercialSettlementMode.ExternalSettlement"/>.</summary>
    public ExternalSettlementStatus ExternalSettlementStatus { get; set; } =
        ExternalSettlementStatus.NotApplicable;

    /// <summary>Operator-supplied external accounting or POS settlement reference (max 200 characters).</summary>
    public string? ExternalSettlementReference { get; set; }

    /// <summary>UTC timestamp when external settlement was explicitly confirmed.</summary>
    public DateTime? ExternalSettlementConfirmedAtUtc { get; set; }

    /// <summary>Identifier of the actor who confirmed external settlement.</summary>
    public Guid? ExternalSettlementConfirmedByActorId { get; set; }

    /// <summary>True when no transition leads out of the current <see cref="Status"/>.</summary>
    public bool IsTerminal => ReservationLifecycle.IsTerminal(Status);

    /// <summary>
    /// Whether moving to <paramref name="to"/> is legal from the current <see cref="Status"/>.
    /// Pure — call this to decide, then <see cref="TransitionTo"/> to act.
    ///
    /// Command handlers branch on this rather than catching the exception from
    /// <see cref="TransitionTo"/>, because they must return a localised <c>Result</c> failure and this
    /// module's domain layer cannot see <c>Result</c>/<c>Error</c> (they live in Core.Application,
    /// which Domain does not — and must not — reference). So the split is deliberate: the domain owns
    /// the rule, the handler owns how the rule is reported to a caller.
    /// </summary>
    /// <param name="to">Target <see cref="ReservationStatus"/> to check.</param>
    /// <returns><c>true</c> if the transition is permitted; otherwise <c>false</c>.</returns>
    public bool CanTransitionTo(ReservationStatus to) => ReservationLifecycle.IsAllowed(Status, to);

    /// <summary>
    /// Applies a lifecycle transition, or throws when <paramref name="to"/> is not reachable from the
    /// current <see cref="Status"/> per Decision Register D-01.
    ///
    /// Throwing rather than returning a failure is intentional: a caller that reaches this without
    /// first consulting <see cref="CanTransitionTo"/> has a logic defect, not a user-input problem,
    /// and the alternative — a bool nobody is forced to read — is what let the pre-VEN-05 handlers
    /// mutate <see cref="Status"/> unchecked in the first place. Handlers that can fail legitimately
    /// (a concurrent command moved the row) check first and return their own localised error.
    ///
    /// This is the in-memory guard only. It decides whether an edge is legal; it does not decide who
    /// wins when two commands race for the same edge. That remains
    /// <c>IReservationRepository.TryTransitionStatusAsync</c>'s compare-and-swap, which this
    /// deliberately does not replace — legality is a domain question, and atomicity is a persistence
    /// one. Both are required: the CAS alone would happily apply an illegal edge, and this alone
    /// would let two racing callers both pass.
    /// </summary>
    /// <param name="to">Target <see cref="ReservationStatus"/> to transition to.</param>
    /// <exception cref="InvalidOperationException">The transition is not permitted by the lifecycle matrix.</exception>
    public void TransitionTo(ReservationStatus to)
    {
        if (!CanTransitionTo(to))
        {
            // Names both states: this surfaces in an operator-facing log, where "invalid transition"

            // alone costs a debugging session to turn back into the two states involved.

            throw new InvalidOperationException(
                $"Reservation {Id} cannot transition from {Status} to {to}. "
                    + $"Allowed from {Status}: {FormatAllowed()}."
            );
        }

        Status = to;
    }

    /// <summary>
    /// Records the durable commercial handoff after T06 has bound a snapshot on this reservation.
    /// The surrounding RSB unit of work captures this neutral event in its transactional outbox,
    /// so Finance can materialize a receivable after commit without reading RSB persistence.
    /// </summary>
    /// <param name="facilityResourceProfileId">Identifier of the FacilityOperations profile governing the booked resource.</param>
    public void RecordCommercialSnapshotBound(
        Guid facilityResourceProfileId,
        Guid? branchId = null,
        Guid? siteId = null,
        Guid? departmentId = null
    )
    {
        if (
            TenantId is not Guid tenantId
            || PriceSnapshotId is not Guid priceSnapshotId
            || Status != ReservationStatus.Confirmed
            || facilityResourceProfileId == Guid.Empty
        )
        {
            throw new InvalidOperationException(
                "A commercial snapshot event requires a confirmed, tenant-owned reservation with a bound snapshot and facility profile."
            );
        }

        AddDomainEvent(
            new ReservationCommercialSnapshotBoundEvent(
                tenantId,
                Id,
                priceSnapshotId,
                ResourceId,
                facilityResourceProfileId,
                CustomerContactId,
                PayerContactId,
                branchId,
                siteId,
                departmentId,
                SettlementMode
            )
        );
    }

    /// <summary>
    /// Records the commercial consequence of a successful T14/T15 allocation CAS. The price
    /// snapshots remain CatalogPricing-owned immutable evidence; this aggregate carries only their
    /// opaque identifiers and emits a neutral event for Finance's corrective ledger.
    /// </summary>
    /// <param name="previousPriceSnapshotId">Identifier of the price snapshot bound prior to the change.</param>
    /// <param name="facilityResourceProfileId">Identifier of the FacilityOperations profile governing the booked resource.</param>
    /// <param name="transitionCode">Transition code identifying the commercial change (e.g. T14 or T15).</param>
    /// <param name="changedByActorId">Optional identifier of the operator initiating the change.</param>
    public void RecordCommercialSnapshotChanged(
        Guid previousPriceSnapshotId,
        Guid facilityResourceProfileId,
        string transitionCode,
        Guid? changedByActorId
    )
    {
        if (
            TenantId is not Guid tenantId
            || tenantId == Guid.Empty
            || previousPriceSnapshotId == Guid.Empty
            || PriceSnapshotId is not Guid priceSnapshotId
            || priceSnapshotId == Guid.Empty
            || facilityResourceProfileId == Guid.Empty
            || string.IsNullOrWhiteSpace(transitionCode)
        )
        {
            throw new InvalidOperationException(
                "A confirmed reservation with valid commercial facts is required."
            );
        }

        AddDomainEvent(
            new ReservationCommercialSnapshotChangedEvent(
                tenantId,
                Id,
                previousPriceSnapshotId,
                priceSnapshotId,
                ResourceId,
                facilityResourceProfileId,
                transitionCode,
                changedByActorId
            )
        );
    }

    private string FormatAllowed()
    {
        var allowed = ReservationLifecycle.AllowedFrom(Status);

        return allowed.Count == 0 ? "none (terminal state)" : string.Join(", ", allowed);
    }
}
