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

    /// <summary>
    /// Atomically reserves a batch lease of <paramref name="count"/> slots with a TTL expiry.
    /// Hard-blocks when Used + Reserved + count exceeds Max (when Max != -1) or PoolMax.
    /// </summary>
    Task<QuotaReservationLeaseResult> TryReserveSlotsAsync(
        Guid tenantId,
        string resourceType,
        int count,
        TimeSpan ttl,
        string correlationKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Idempotently settles a batch lease once chunk processing finishes: decrements Reserved
    /// by the full leased amount and increments Used by <paramref name="actualConfirmedCount"/>.
    /// </summary>
    Task ReconcileReservationLeaseAsync(
        Guid leaseId,
        int actualConfirmedCount,
        CancellationToken ct = default
    );

    /// <summary>
    /// Releases all expired active leases whose TTL elapsed, decrementing Reserved safely.
    /// </summary>
    Task<int> ReleaseExpiredReservationLeasesAsync(CancellationToken ct = default);

    /// <summary>
    /// Returns a pre-flight snapshot of current usage, reservations, and limit for UI/dry-run gates.
    /// </summary>
    Task<QuotaStatusSnapshot> GetQuotaStatusAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reads multiple persisted quota counter snapshots for <paramref name="tenantId"/> in a single
    /// batched store query. Returns <c>null</c> only for legacy test doubles that do not implement batching.
    /// </summary>
    Task<IReadOnlyDictionary<string, QuotaStatusSnapshot>?> GetQuotaStatusesByTenantAsync(
        Guid tenantId,
        IReadOnlyCollection<string>? resourceTypes = null,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<string, QuotaStatusSnapshot>?>(null);

    /// <summary>
    /// Ensures a quota counter row exists for <paramref name="tenantId"/> and <paramref name="resourceType"/>,
    /// synchronizing <c>Max</c> to <paramref name="maxLimit"/> without erasing existing usage or active
    /// reservations, and initializing <c>Used</c> from <paramref name="currentUsed"/> when created or zero.
    /// </summary>
    Task EnsureCounterAsync(
        Guid tenantId,
        string resourceType,
        int maxLimit,
        int currentUsed,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reads the current optimistic version stamp of a standing quota counter for CAS conflict detection.
    /// Returns <c>null</c> on legacy test doubles.
    /// </summary>
    Task<StandingQuotaStamp?> GetStandingQuotaVersionStampAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    ) => Task.FromResult<StandingQuotaStamp?>(null);

    /// <summary>
    /// Atomically settles an optional reservation lease (if <paramref name="leaseId"/> is still active)
    /// and CAS-synchronizes the standing <c>Used</c> count to <paramref name="authoritativeUsedCount"/>
    /// without mutating periodic <c>UsagePeriodStartUtc</c> anchors or wiping unrelated active holds.
    /// Returns <c>null</c> on legacy test doubles so callers can fall back gracefully.
    /// </summary>
    Task<StandingQuotaSyncStatus?> TrySynchronizeStandingQuotaAsync(
        Guid tenantId,
        string resourceType,
        int? authoritativeUsedCount,
        Guid? leaseId = null,
        bool releaseLegacyReservation = false,
        StandingQuotaStamp? expectedStamp = null,
        CancellationToken ct = default
    ) => Task.FromResult<StandingQuotaSyncStatus?>(null);
}

/// <summary>
/// Optimistic CAS stamp for standing quota counter synchronization.
/// </summary>
public sealed record StandingQuotaStamp(bool Exists, DateTime? ModifiedAtUtc);

/// <summary>
/// Outcome of an atomic standing-quota synchronization attempt.
/// </summary>
public enum StandingQuotaSyncStatus
{
    Applied = 0,
    StaleConflict = 1,
    Failed = 2,
}

/// <summary>
/// Pool status for a single resource type.
/// </summary>
public record QuotaPoolStatus(int PoolUsed, int PoolMax);

public sealed record QuotaReservationLeaseResult(
    bool Allowed,
    Guid? LeaseId,
    int ReservedCount,
    int RemainingSlots,
    int MaxLimit,
    string? DenialReason
);

public sealed record QuotaStatusSnapshot(
    bool IsEnforced,
    int Used,
    int Reserved,
    int MaxLimit,
    int RemainingSlots,
    Guid? PoolRootTenantId = null,
    int? PoolMax = null,
    int? PoolUsage = null,
    bool IsLookupFailure = false
);
