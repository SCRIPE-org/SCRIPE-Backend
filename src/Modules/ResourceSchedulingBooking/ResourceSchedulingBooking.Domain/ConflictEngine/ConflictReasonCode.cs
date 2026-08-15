namespace ResourceSchedulingBooking.Domain.ConflictEngine;

/// <summary>
/// Which conflict dimension caused a rejection. Architecture Map §6.5 names 11 dimensions
/// (Exclusive overlap · Shared capacity · Parent/child composition · Named unit · Composite
/// dependency · Alternative pool · Availability/blackout · Maintenance/safety · Agreement
/// entitlement · Staff/resource dependency · Quota/policy); Slice B ships backing entities for
/// only two capacity models (Decision Register, 2026-08-07 changelog entry —
/// <see cref="Entities.ResourceAllocationMode.SingleUnit"/> and
/// <see cref="Entities.ResourceAllocationMode.PooledUnits"/>), so only the dimensions reachable
/// from those two models plus Availability/blackout are represented here.
///
/// This is a domain-level identifier, not the wire-level API error taxonomy string
/// (<c>conflict.resource-unavailable</c>, <c>conflict.row-version</c> — Architecture Map §11.1).
/// Mapping a rejected <see cref="ConflictEvaluation"/> to an HTTP-facing <c>Error</c> is an
/// Application-layer concern outside this project's dependency direction (Domain must not
/// reference Core.Application).
///
/// Explicit integer values per architecture rule BE-026.
/// </summary>
public enum ConflictReasonCode
{
    /// <summary>Exclusive (SingleUnit) resource already has an overlapping active allocation.</summary>
    ExclusiveOverlap = 0,

    /// <summary>SharedCapacity (PooledUnits): consumed + requested exceeds the effective capacity.</summary>
    SharedCapacityExceeded = 1,

    /// <summary>The effective interval is not fully covered by the resolved availability projection.</summary>
    AvailabilityNotOpen = 2,

    /// <summary>No capacity policy was supplied for the resource being evaluated — a caller/data
    /// wiring problem, not a genuine booking conflict.</summary>
    CapacityPolicyMissing = 3,

    /// <summary>
    /// Never produced by <see cref="ConflictEvaluator.Evaluate"/> itself. Reserved so a persistence
    /// layer applying the compare-and-swap protocol (Decision Register D-24) can express a stale
    /// <c>ResourceCapacityBucket.Version</c> outcome (<c>conflict.row-version</c>) using the same
    /// <see cref="ConflictEvaluation"/> shape, distinguishable from a genuine hard rejection via
    /// <see cref="ConflictEvaluation.IsRetryable"/>.
    /// </summary>
    ConcurrencyRetryRequired = 4,
}
