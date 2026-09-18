namespace Core.Domain.Events;

/// <summary>
/// Neutral, durable fact that a confirmed reservation's commercial commitment changed after a
/// T14/T15 allocation move. Finance uses the two immutable Catalog snapshots to write a
/// corrective receivable adjustment; it never re-prices the reservation or reads RSB storage.
/// </summary>
public sealed record ReservationCommercialSnapshotChangedEvent(
    Guid TenantId,
    Guid ReservationId,
    Guid PreviousPriceSnapshotId,
    Guid PriceSnapshotId,
    Guid SchedulableResourceId,
    Guid FacilityResourceProfileId,
    string TransitionCode,
    Guid? ChangedByActorId
) : DomainEvent;
