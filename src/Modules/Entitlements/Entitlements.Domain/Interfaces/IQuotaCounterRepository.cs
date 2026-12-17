using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for QuotaCounter — supports atomic reservation pattern and pooled quota checks.
/// </summary>
public interface IQuotaCounterRepository
{
    /// <summary>Gets the counter for a specific tenant and resource type.</summary>
    Task<QuotaCounter?> GetAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>Gets all counters for a tenant (all resource types).</summary>
    Task<IReadOnlyList<QuotaCounter>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the total pool usage (SUM of Used + Reserved) across all tenants sharing the same pool root.
    /// </summary>
    Task<int> GetPoolUsageAsync(
        Guid poolRootTenantId,
        string resourceType,
        CancellationToken ct = default
    );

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
    /// Decrements Reserved, increments Used.
    /// </summary>
    Task ConfirmReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Releases a reservation if the create failed (rollback).
    /// Decrements Reserved only.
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
    /// Creates the counter row for this tenant/resource pair, or updates its LIMITS in place.
    ///
    /// Deliberately takes scalars rather than a <see cref="QuotaCounter"/> (D-Q4): the entity-shaped
    /// predecessor copied <c>Used</c> and <c>Reserved</c> off the passed instance, so provisioning —
    /// which constructs its entity with both at zero — erased live usage on every run. Scalars make
    /// that class of mistake unrepresentable.
    ///
    /// On insert, usage starts at zero because none exists yet. On update, usage is untouched.
    /// </summary>
    /// <summary>
    /// Sets <c>Max</c> to <paramref name="max"/> on every counter row for the tenant, in one
    /// statement, leaving <c>Used</c>, <c>Reserved</c> and the pool configuration untouched.
    /// Returns the number of rows affected. VEN-01B's revocation primitive.
    /// </summary>
    Task<int> SetMaxForTenantAsync(Guid tenantId, int max, CancellationToken ct = default);

    Task UpsertLimitsAsync(
        Guid tenantId,
        string resourceType,
        int max,
        Guid? poolRootTenantId,
        int poolMax,
        CancellationToken ct = default
    );

    /// <summary>
    /// VEN-11B.1. Overwrites this counter's usage with authoritative counts for
    /// <paramref name="periodStartUtc"/>, and re-anchors <c>UsagePeriodStartUtc</c> to it.
    /// Returns rows affected: 1 when applied, 0 when refused or when no counter exists.
    ///
    /// Takes BOTH counts because neither may be inferred. Its predecessor took only
    /// <paramref name="used"/> and then set <c>Reserved = 0</c> unconditionally, which would have
    /// released the quota of every in-flight hold for the tenant — the counter would then
    /// under-report and permit overbooking, making the method worse to call than to leave unused.
    /// <paramref name="reserved"/> is supplied by the caller from live hold rows.
    ///
    /// Period handling, given the stored anchor:
    /// <list type="bullet">
    /// <item>older, or null — rolls forward. <paramref name="used"/> is the NEW period's count, so
    /// re-anchoring performs the monthly reset as a consequence rather than as a separate step.</item>
    /// <item>equal — updates in place.</item>
    /// <item>newer — REFUSED, returning 0. A delayed or re-queued sweep carrying last month's counts
    /// must not overwrite this month's; restoring a stale <c>Used</c> that sat at <c>Max</c> would
    /// lock the tenant out for the remainder of the current month.</item>
    /// </list>
    ///
    /// Usage is all it writes: <c>Max</c>, <c>PoolRootTenantId</c> and <c>PoolMax</c> belong to
    /// provisioning (D-Q4), and that separation runs in both directions. The write is conditional
    /// on the usage values and period anchor observed before it: a reserve/confirm/release delta
    /// that lands concurrently wins, and reconciliation returns 0 for the next sweep to retry
    /// rather than overwriting that live delta with a stale source snapshot.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Either count is negative.</exception>
    Task<int> ReconcileAsync(
        Guid tenantId,
        string resourceType,
        int used,
        int reserved,
        DateTime periodStartUtc,
        CancellationToken ct = default
    );

    Task<QuotaLeaseOutcome> TryReserveSlotsAsync(
        Guid tenantId,
        string resourceType,
        int count,
        TimeSpan ttl,
        string correlationKey,
        CancellationToken ct = default
    );

    Task ReconcileReservationLeaseAsync(
        Guid leaseId,
        int actualConfirmedCount,
        CancellationToken ct = default
    );

    Task<int> ReleaseExpiredReservationLeasesAsync(CancellationToken ct = default);

    Task<QuotaCounterSnapshot> GetQuotaStatusAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reads multiple quota counter snapshots for <paramref name="tenantId"/> in a single query.
    /// </summary>
    Task<IReadOnlyDictionary<string, QuotaCounterSnapshot>?> GetQuotaStatusesAsync(
        Guid tenantId,
        IReadOnlyCollection<string>? resourceTypes = null,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<string, QuotaCounterSnapshot>?>(null);

    /// <summary>
    /// Ensures a quota counter row exists for <paramref name="tenantId"/> and <paramref name="resourceType"/>,
    /// updating <c>Max</c> to <paramref name="maxLimit"/> without erasing existing usage or active reservations,
    /// and initializing <c>Used</c> from <paramref name="currentUsed"/> when newly inserted or still zero.
    /// </summary>
    Task EnsureCounterAsync(
        Guid tenantId,
        string resourceType,
        int maxLimit,
        int currentUsed,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reads the current optimistic version stamp (<c>ModifiedAt</c>) for standing quota CAS checks.
    /// </summary>
    Task<(bool Exists, DateTime? ModifiedAtUtc)> GetStandingVersionStampAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    ) => Task.FromResult((false, (DateTime?)null));

    /// <summary>
    /// Atomically settles an active reservation lease (if <paramref name="leaseId"/> is still active)
    /// and synchronizes standing <c>Used</c> count to <paramref name="authoritativeUsedCount"/>
    /// with optimistic CAS validation when <paramref name="enforceVersionStamp"/> is true.
    /// </summary>
    Task<QuotaStandingSyncOutcome> TrySynchronizeStandingQuotaAsync(
        Guid tenantId,
        string resourceType,
        int? authoritativeUsedCount,
        Guid? leaseId = null,
        bool releaseLegacyReservation = false,
        bool enforceVersionStamp = false,
        DateTime? expectedModifiedAtUtc = null,
        CancellationToken ct = default
    ) => Task.FromResult(QuotaStandingSyncOutcome.Applied);
}

/// <summary>
/// Repository outcome for atomic standing-quota synchronization.
/// </summary>
public enum QuotaStandingSyncOutcome
{
    Applied = 0,
    StaleConflict = 1,
}

/// <summary>
/// Outcome returned when attempting to lease quota capacity.
/// </summary>
public sealed record QuotaLeaseOutcome(
    bool Allowed,
    Guid? LeaseId,
    int ReservedCount,
    int RemainingAfter,
    int MaxLimit,
    string? DenialReason
);

/// <summary>
/// Snapshot of a tenant's quota usage, reservations, and limits.
/// </summary>
public sealed record QuotaCounterSnapshot(
    bool IsEnforced,
    int Used,
    int Reserved,
    int MaxLimit,
    int RemainingSlots,
    Guid? PoolRootTenantId = null,
    int? PoolMax = null,
    int? PoolUsage = null
);
