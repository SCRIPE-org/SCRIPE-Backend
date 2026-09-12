namespace Core.Application.Abstractions;

/// <summary>
/// Abstraction for quota counter operations (reserve/confirm/release/increment/decrement).
/// Lives in Core so that Identity module can use it without importing Entitlements.
///
/// Default implementation (NoOpQuotaCounterService) is a pass-through that always
/// succeeds, so the system works identically when the Entitlements module is not deployed.
///
/// When Entitlements IS deployed, it registers its real implementation that backs
/// operations against the QuotaCounter table.
/// </summary>
public interface IQuotaCounterService
{
    /// <summary>
    /// Atomically reserves one slot if quota allows.
    /// Checks both per-tenant limit AND pooled limit (if applicable).
    /// Returns true if reserved, false if quota full.
    /// </summary>
    Task<bool> TryReserveSlotAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Confirms a reservation after the resource was successfully created.
    /// </summary>
    Task ConfirmReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Releases a reservation if the create failed (rollback).
    /// </summary>
    Task ReleaseReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Increments Used count directly (for cases where reservation isn't used).
    /// </summary>
    Task IncrementUsedAsync(Guid tenantId, string resourceType, CancellationToken ct = default);

    /// <summary>
    /// Decrements Used count (on resource deletion).
    /// </summary>
    Task DecrementUsedAsync(Guid tenantId, string resourceType, CancellationToken ct = default);

    /// <summary>
    /// VEN-11B.1. Overwrites a tenant's usage counters with authoritative counts for a usage period,
    /// re-anchoring the period in the same write. Returns true when applied.
    ///
    /// Exists on this Core abstraction, not just the Entitlements repository, because the module
    /// that can compute the truth is not the module that owns the counter: reservation usage is
    /// derived from booking history and live holds, both owned by ResourceSchedulingBooking, while
    /// the counter row belongs to Entitlements. The counting module pushes its numbers across this
    /// boundary — the same direction <c>ReleaseReservationAsync</c> already travels — rather than
    /// Entitlements reaching into another module's tables.
    ///
    /// Both counts are required and neither is inferred. A caller that cannot determine one of them
    /// must not call this.
    /// </summary>
    Task<bool> ReconcileAsync(
        Guid tenantId,
        string resourceType,
        int used,
        int reserved,
        DateTime periodStartUtc,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets pool usage and limits for a tenant (for dashboard display).
    /// Returns null values if pooling is not configured.
    /// </summary>
    Task<QuotaPoolStatus?> GetPoolStatusAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );
}

/// <summary>
/// Pool status for a single resource type.
/// </summary>
public record QuotaPoolStatus(int PoolUsed, int PoolMax);
