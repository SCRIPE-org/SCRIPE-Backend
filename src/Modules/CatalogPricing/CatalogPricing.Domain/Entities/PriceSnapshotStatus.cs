namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Immutable commercial commitment lifecycle. A pending snapshot is safe to capture before the
/// Booking confirmation transaction; only a separately recorded bind makes it the price attached
/// to a reservation.
/// </summary>
public enum PriceSnapshotStatus
{
    PendingBinding = 0,
    Bound = 1,
    Superseded = 2,
    Abandoned = 3,
}
