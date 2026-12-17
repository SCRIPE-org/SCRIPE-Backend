using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Domain.Specifications;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of IQuotaCounterRepository.
///
/// VEN-01A: every mutation is a single guarded <c>UPDATE</c> that expresses the change as a delta
/// (<c>Reserved = Reserved + 1</c>) with the invariant in the <c>WHERE</c> clause, never as an
/// absolute value computed in application memory. The rows-affected count is the outcome signal.
///
/// This class previously carried the comment "Uses atomic SQL updates for reservation pattern to
/// prevent race conditions" while doing the exact opposite — read the row, edit it in memory, write
/// the computed total back. Twenty concurrent callers against a quota of five all observed room and
/// all committed, a four-fold overrun with fifteen lost updates
/// (`QuotaCounterAtomicityTests.ConcurrentReserves_NeverExceedMax`). The comment is now a
/// description rather than an aspiration.
///
/// Guarded <c>ExecuteUpdate</c> rather than an EF concurrency token, matching the idiom already
/// chosen elsewhere in this codebase (D-24's <c>ResourceCapacityBucket</c> CAS, VEN-05's
/// <c>ReservationRepository.TryTransitionStatusAsync</c>): a token converts a lost update into a
/// retry storm under precisely the contention it is meant to survive.
/// </summary>
public partial class QuotaCounterRepository : IQuotaCounterRepository
{
    private readonly EntitlementsDbContext _db;
    private readonly ILogger<QuotaCounterRepository> _logger;
    private readonly IRlsElevationScope? _rlsElevation;

    public QuotaCounterRepository(
        EntitlementsDbContext db,
        ILogger<QuotaCounterRepository> logger,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _logger = logger;
        _rlsElevation = rlsElevation;
    }

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "No QuotaCounter found for tenant {TenantId}, resource {ResourceType}. Skipping reservation (no quota enforced)."
    )]
    private partial void LogNoQuotaCounterFound(Guid tenantId, string resourceType);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Per-tenant quota full for {TenantId}/{ResourceType}: {Used}+{Reserved} >= {Max}"
    )]
    private partial void LogPerTenantQuotaFull(
        Guid tenantId,
        string resourceType,
        int used,
        int reserved,
        int max
    );

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Pool quota full for root {RootTenantId}/{ResourceType}: pool usage {PoolUsage} >= {PoolMax}"
    )]
    private partial void LogPoolQuotaFull(
        Guid rootTenantId,
        string resourceType,
        int poolUsage,
        int poolMax
    );

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Reserved slot for {TenantId}/{ResourceType}: Used={Used}, Reserved={Reserved}, Max={Max}"
    )]
    private partial void LogReservedSlot(
        Guid tenantId,
        string resourceType,
        int used,
        int reserved,
        int max
    );

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Confirmed reservation for {TenantId}/{ResourceType}: Used={Used}, Reserved={Reserved}"
    )]
    private partial void LogConfirmedReservation(
        Guid tenantId,
        string resourceType,
        int used,
        int reserved
    );

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Released reservation for {TenantId}/{ResourceType}: Reserved={Reserved}"
    )]
    private partial void LogReleasedReservation(Guid tenantId, string resourceType, int reserved);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Reconciling {TenantId}/{ResourceType}: counter={CounterUsed}, actual={ActualCount}. Correcting."
    )]
    private partial void LogReconciling(
        Guid tenantId,
        string resourceType,
        int counterUsed,
        int actualCount
    );

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Reconcile skipped for {TenantId}/{ResourceType}: supplied period {SuppliedPeriod:O} is older than the anchored period {AnchoredPeriod:O}. A delayed sweep must not overwrite a newer period."
    )]
    private partial void LogReconcileSkippedStalePeriod(
        Guid tenantId,
        string resourceType,
        DateTime suppliedPeriod,
        DateTime anchoredPeriod
    );

    public async Task<QuotaCounter?> GetAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        return await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<QuotaCounter>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q => q.TenantId == tenantId && !q.IsDeleted)
            .ToListAsync(ct);
    }

    public async Task<int> GetPoolUsageAsync(
        Guid poolRootTenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "QuotaCounterRepository.GetPoolUsageAsync"
        );

        return await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q =>
                q.PoolRootTenantId == poolRootTenantId
                && q.ResourceType == resourceType
                && !q.IsDeleted
            )
            .SumAsync(q => q.Used + q.Reserved, ct);
    }

    /// <summary>
    /// Reads the root pool counter and aggregates usage across all member tenants in the pool
    /// within a narrow <see cref="RlsElevationReason.PlatformCrossTenant"/> scope so child-tenant
    /// callers cannot bypass pooled quota limits when DB-RLS hides sibling and root tenant rows.
    /// </summary>
    private async Task<(QuotaCounter? RootCounter, int PoolUsage)> GetPoolCounterAndUsageAsync(
        Guid poolRootTenantId,
        string resourceType,
        CancellationToken ct
    )
    {
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "QuotaCounterRepository.GetPoolCounterAndUsageAsync"
        );

        var rootCounter = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                q =>
                    q.TenantId == poolRootTenantId
                    && q.ResourceType == resourceType
                    && !q.IsDeleted,
                ct
            );

        if (rootCounter is null || rootCounter.PoolMax == -1)
        {
            return (rootCounter, 0);
        }

        var poolUsage = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q =>
                q.PoolRootTenantId == poolRootTenantId
                && q.ResourceType == resourceType
                && !q.IsDeleted
            )
            .SumAsync(q => q.Used + q.Reserved, ct);

        return (rootCounter, poolUsage);
    }

    public async Task<bool> TryReserveSlotAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        var counter = await GetAsync(tenantId, resourceType, ct);
        if (counter == null)
        {
            LogNoQuotaCounterFound(tenantId, resourceType);
            return true; // No counter = no quota enforced
        }

        // Check 1: Per-tenant limit
        if (counter.Max != -1 && (counter.Used + counter.Reserved) >= counter.Max)
        {
            LogPerTenantQuotaFull(
                tenantId,
                resourceType,
                counter.Used,
                counter.Reserved,
                counter.Max
            );
            return false;
        }

        // Check 2: Pooled limit (if applicable)
        if (counter.PoolRootTenantId.HasValue)
        {
            var (rootCounter, poolUsage) = await GetPoolCounterAndUsageAsync(
                counter.PoolRootTenantId.Value,
                resourceType,
                ct
            );
            if (
                rootCounter != null
                && rootCounter.PoolMax != -1
                && poolUsage >= rootCounter.PoolMax
            )
            {
                LogPoolQuotaFull(
                    counter.PoolRootTenantId.Value,
                    resourceType,
                    poolUsage,
                    rootCounter.PoolMax
                );
                return false;
            }
        }

        // The per-tenant limit re-stated as a WHERE predicate. The check above is an early-out that
        // produces a better log line; THIS is the enforcement, because it is evaluated by the engine
        // as part of the same statement that performs the write. Max == -1 means unlimited (D-Q1).
        var rows = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q =>
                q.Id == counter.Id && !q.IsDeleted && (q.Max == -1 || q.Used + q.Reserved < q.Max)
            )
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.Reserved, q => q.Reserved + 1), ct);

        if (rows == 0)
        {
            // Lost the race: another caller consumed the last slot between the read above and this
            // write. Indistinguishable from an ordinary rejection to the caller, and correctly so.
            LogPerTenantQuotaFull(
                tenantId,
                resourceType,
                counter.Used,
                counter.Reserved,
                counter.Max
            );
            return false;
        }

        LogReservedSlot(tenantId, resourceType, counter.Used, counter.Reserved + 1, counter.Max);
        return true;
    }

    public async Task ConfirmReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        var counter = await GetAsync(tenantId, resourceType, ct);
        if (counter == null)
            return;

        // Both columns in ONE statement: a hold becoming a confirmed reservation must never be
        // observable as half-applied. The CASE guard keeps Reserved off the floor without a second
        // round trip, preserving the old Math.Max behaviour atomically, while advancing ModifiedAt
        // so standing-quota CAS reconciliation detects concurrent updates.
        var nextModifiedAt = NextVersionStamp(counter.ModifiedAt);
        await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q => q.Id == counter.Id && !q.IsDeleted)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(q => q.Reserved, q => q.Reserved > 0 ? q.Reserved - 1 : 0)
                        .SetProperty(q => q.Used, q => q.Used + 1)
                        .SetProperty(q => q.ModifiedAt, nextModifiedAt),
                ct
            );

        LogConfirmedReservation(
            tenantId,
            resourceType,
            counter.Used + 1,
            Math.Max(0, counter.Reserved - 1)
        );
    }

    public async Task ReleaseReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        var counter = await GetAsync(tenantId, resourceType, ct);
        if (counter == null)
            return;

        // `Reserved > 0` in the WHERE is what makes underflow impossible rather than merely
        // clamped: compensating releases genuinely outnumber reservations in the wild (CreateHold
        // releases on four failure paths plus a catch-all, and the expiry job may release the same
        // hold again later), and a negative Reserved would silently grant free quota forever after.
        await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q => q.Id == counter.Id && q.Reserved > 0 && !q.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.Reserved, q => q.Reserved - 1), ct);

        LogReleasedReservation(tenantId, resourceType, Math.Max(0, counter.Reserved - 1));
    }

    public async Task IncrementUsedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        var counter = await GetAsync(tenantId, resourceType, ct);
        if (counter == null)
            return;

        var nextModifiedAt = NextVersionStamp(counter.ModifiedAt);
        await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q => q.Id == counter.Id && !q.IsDeleted)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(q => q.Used, q => q.Used + 1)
                        .SetProperty(q => q.ModifiedAt, nextModifiedAt),
                ct
            );
    }

    public async Task DecrementUsedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        var counter = await GetAsync(tenantId, resourceType, ct);
        if (counter == null)
            return;

        var nextModifiedAt = NextVersionStamp(counter.ModifiedAt);
        await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q => q.Id == counter.Id && q.Used > 0 && !q.IsDeleted)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(q => q.Used, q => q.Used - 1)
                        .SetProperty(q => q.ModifiedAt, nextModifiedAt),
                ct
            );
    }

    public async Task<int> SetMaxForTenantAsync(
        Guid tenantId,
        int max,
        CancellationToken ct = default
    ) =>
        // One statement across all of the tenant's counters, and limits only — the same D-Q4
        // separation UpsertLimitsAsync enforces. Revocation must not disturb Used or Reserved:
        // confirmed bookings remain valid, and the usage history is what VEN-11's monthly reset and
        // reconciliation will read.
        await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q => q.TenantId == tenantId && !q.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.Max, max), ct);

    public async Task UpsertLimitsAsync(
        Guid tenantId,
        string resourceType,
        int max,
        Guid? poolRootTenantId,
        int poolMax,
        CancellationToken ct = default
    )
    {
        var existing = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted,
                ct
            );
        if (existing != null)
        {
            await UpdateLimitsByIdAsync(existing.Id, tenantId, max, poolRootTenantId, poolMax, ct);
            return;
        }

        // First provisioning for this pair: usage starts at zero because there is no usage yet,
        // which is a different statement from the one above.
        var counter = new QuotaCounter
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ResourceType = resourceType,
            Used = 0,
            Reserved = 0,
            Max = max,
            PoolRootTenantId = poolRootTenantId,
            PoolMax = poolMax,
        };

        await _db.QuotaCounters.AddAsync(counter, ct);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Concurrent provisioning race — detach duplicate entity and update the winning row's limits only.
            _db.Entry(counter).State = EntityState.Detached;
            existing = await _db
                .QuotaCounters.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted,
                    ct
                );
            if (existing == null)
            {
                throw;
            }

            await UpdateLimitsByIdAsync(existing.Id, tenantId, max, poolRootTenantId, poolMax, ct);
        }
    }

    private Task UpdateLimitsByIdAsync(
        Guid id,
        Guid tenantId,
        int max,
        Guid? poolRootTenantId,
        int poolMax,
        CancellationToken ct
    ) =>
        // Limits only, by construction (D-Q4). The method this replaced took a whole
        // QuotaCounter and copied all five columns off it, so provisioning — which builds its
        // entity with Used = 0, Reserved = 0 — silently zeroed live usage every time it ran.
        // Taking scalars instead of an entity means a caller cannot pass usage values even by
        // accident, so the defect is not reintroducible rather than merely fixed.
        _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q => q.Id == id && q.TenantId == tenantId && !q.IsDeleted)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(q => q.Max, max)
                        .SetProperty(q => q.PoolRootTenantId, poolRootTenantId)
                        .SetProperty(q => q.PoolMax, poolMax),
                ct
            );

    public async Task EnsureCounterAsync(
        Guid tenantId,
        string resourceType,
        int maxLimit,
        int currentUsed,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(resourceType))
        {
            return;
        }

        var normalizedUsed = Math.Max(0, currentUsed);
        var existing = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted,
                ct
            );

        if (existing == null)
        {
            var counter = new QuotaCounter
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ResourceType = resourceType,
                Used = normalizedUsed,
                Reserved = 0,
                Max = maxLimit,
                PoolRootTenantId = null,
                PoolMax = -1,
            };

            await _db.QuotaCounters.AddAsync(counter, ct);
            try
            {
                await _db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException)
            {
                _db.Entry(counter).State = EntityState.Detached;
                existing = await _db
                    .QuotaCounters.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        q =>
                            q.TenantId == tenantId
                            && q.ResourceType == resourceType
                            && !q.IsDeleted,
                        ct
                    );
                if (existing == null)
                {
                    throw;
                }
            }
        }

        if (!_db.Database.IsRelational())
        {
            var tracked = await _db
                .QuotaCounters.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    q => q.Id == existing.Id && q.TenantId == tenantId && !q.IsDeleted,
                    ct
                );
            if (tracked is not null)
            {
                var changed = false;
                if (tracked.Max != maxLimit)
                {
                    tracked.Max = maxLimit;
                    changed = true;
                }

                if (tracked.Reserved == 0 && tracked.Used != normalizedUsed)
                {
                    tracked.Used = normalizedUsed;
                    changed = true;
                }

                if (changed)
                {
                    await _db.SaveChangesAsync(ct);
                }
            }

            return;
        }

        if (existing.Max != maxLimit)
        {
            await _db
                .QuotaCounters.IgnoreQueryFilters()
                .Where(q => q.Id == existing.Id && q.TenantId == tenantId && !q.IsDeleted)
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.Max, maxLimit), ct);
        }

        if (existing.Reserved == 0 && existing.Used != normalizedUsed)
        {
            await _db
                .QuotaCounters.IgnoreQueryFilters()
                .Where(q =>
                    q.Id == existing.Id
                    && q.TenantId == tenantId
                    && q.Reserved == 0
                    && q.Used == existing.Used
                    && !q.IsDeleted
                )
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.Used, normalizedUsed), ct);
        }
    }

    public async Task<int> ReconcileAsync(
        Guid tenantId,
        string resourceType,
        int used,
        int reserved,
        DateTime periodStartUtc,
        CancellationToken ct = default
    )
    {
        // Refused at the boundary rather than left to the D-Q5 CHECK constraints. Those would also
        // reject it, but as a raw DbException from inside EF, which says nothing about which caller
        // computed a negative count.
        ArgumentOutOfRangeException.ThrowIfNegative(used);
        ArgumentOutOfRangeException.ThrowIfNegative(reserved);

        var counter = await GetAsync(tenantId, resourceType, ct);
        if (counter == null)
        {
            // No counter means no quota regime is provisioned for this pair (VEN-01B). Reconciliation
            // corrects counters; it must never create one — provisioning owns that.
            LogNoQuotaCounterFound(tenantId, resourceType);
            return 0;
        }

        if (counter.UsagePeriodStartUtc > periodStartUtc)
        {
            // A delayed or re-queued sweep carrying an older period's counts. Applying it would
            // restore a stale Used over the live period's, and if that stale value sat at Max the
            // tenant would be locked out for the rest of the current month.
            LogReconcileSkippedStalePeriod(
                tenantId,
                resourceType,
                periodStartUtc,
                counter.UsagePeriodStartUtc.Value
            );
            return 0;
        }

        LogReconciling(tenantId, resourceType, counter.Used, used);

        // Absolute assignment is correct here and nowhere else: reconciliation exists to overwrite a
        // drifted counter with authoritative counts. It is nevertheless a compare-and-set against
        // the usage snapshot read above. A reserve/confirm/release that lands after that read changes
        // Used or Reserved, causing this UPDATE to affect zero rows instead of erasing the live delta.
        // The next hourly sweep re-counts from source and retries. The period predicate also closes
        // the race in the earlier stale-period check: a newer-period sweep cannot be overwritten
        // between that check and this write.
        return await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q =>
                q.Id == counter.Id
                && !q.IsDeleted
                && q.Used == counter.Used
                && q.Reserved == counter.Reserved
                && q.UsagePeriodStartUtc == counter.UsagePeriodStartUtc
                && (q.UsagePeriodStartUtc == null || q.UsagePeriodStartUtc <= periodStartUtc)
            )
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(q => q.Used, used)
                        .SetProperty(q => q.Reserved, reserved)
                        .SetProperty(q => q.UsagePeriodStartUtc, periodStartUtc),
                ct
            );
    }

    public async Task<QuotaCounterSnapshot> GetQuotaStatusAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        var counter = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted,
                ct
            );

        if (counter is null)
        {
            return new QuotaCounterSnapshot(false, 0, 0, -1, int.MaxValue);
        }

        var remaining =
            counter.Max == -1
                ? int.MaxValue
                : Math.Max(0, counter.Max - counter.Used - counter.Reserved);

        int? poolMax = null;
        int? poolUsage = null;
        if (counter.PoolRootTenantId.HasValue)
        {
            var (rootCounter, computedPoolUsage) = await GetPoolCounterAndUsageAsync(
                counter.PoolRootTenantId.Value,
                resourceType,
                ct
            );

            if (rootCounter is not null && rootCounter.PoolMax != -1)
            {
                poolMax = rootCounter.PoolMax;
                poolUsage = computedPoolUsage;
                remaining = Math.Min(remaining, Math.Max(0, rootCounter.PoolMax - poolUsage.Value));
            }
        }

        return new QuotaCounterSnapshot(
            IsEnforced: true,
            Used: counter.Used,
            Reserved: counter.Reserved,
            MaxLimit: counter.Max,
            RemainingSlots: remaining,
            PoolRootTenantId: counter.PoolRootTenantId,
            PoolMax: poolMax,
            PoolUsage: poolUsage
        );
    }

    public async Task<QuotaLeaseOutcome> TryReserveSlotsAsync(
        Guid tenantId,
        string resourceType,
        int count,
        TimeSpan ttl,
        string correlationKey,
        CancellationToken ct = default
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0)
        {
            var snap = await GetQuotaStatusAsync(tenantId, resourceType, ct);
            return new QuotaLeaseOutcome(true, null, 0, snap.RemainingSlots, snap.MaxLimit, null);
        }

        if (_db.Database.IsRelational() && _db.Database.CurrentTransaction is null)
        {
            var strategy = _db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var outcome = await TryReserveSlotsCoreAsync(
                    tenantId,
                    resourceType,
                    count,
                    ttl,
                    correlationKey,
                    hasTransaction: true,
                    ct
                );

                if (outcome.Allowed && outcome.LeaseId.HasValue)
                {
                    await tx.CommitAsync(ct);
                }
                else
                {
                    await tx.RollbackAsync(ct);
                }

                return outcome;
            });
        }

        return await TryReserveSlotsCoreAsync(
            tenantId,
            resourceType,
            count,
            ttl,
            correlationKey,
            hasTransaction: _db.Database.CurrentTransaction is not null,
            ct
        );
    }

    private async Task<QuotaLeaseOutcome> TryReserveSlotsCoreAsync(
        Guid tenantId,
        string resourceType,
        int count,
        TimeSpan ttl,
        string correlationKey,
        bool hasTransaction,
        CancellationToken ct
    )
    {
        var counter = await GetAsync(tenantId, resourceType, ct);
        if (counter is null)
        {
            LogNoQuotaCounterFound(tenantId, resourceType);
            return new QuotaLeaseOutcome(true, null, count, int.MaxValue, -1, null);
        }

        if (counter.PoolRootTenantId.HasValue)
        {
            var (rootCounter, poolUsage) = await GetPoolCounterAndUsageAsync(
                counter.PoolRootTenantId.Value,
                resourceType,
                ct
            );
            if (
                rootCounter is not null
                && rootCounter.PoolMax != -1
                && poolUsage + count > rootCounter.PoolMax
            )
            {
                var remPool = Math.Max(0, rootCounter.PoolMax - poolUsage);
                return new QuotaLeaseOutcome(
                    false,
                    null,
                    0,
                    remPool,
                    rootCounter.PoolMax,
                    $"Pool quota exceeded for '{resourceType}': remaining {remPool}, requested {count}."
                );
            }
        }

        var rows = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q =>
                q.Id == counter.Id
                && q.TenantId == tenantId
                && !q.IsDeleted
                && (q.Max == -1 || q.Used + q.Reserved + count <= q.Max)
            )
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.Reserved, q => q.Reserved + count), ct);

        if (rows == 0)
        {
            var fresh = await GetQuotaStatusAsync(tenantId, resourceType, ct);
            return new QuotaLeaseOutcome(
                false,
                null,
                0,
                fresh.RemainingSlots,
                fresh.MaxLimit,
                $"Quota exceeded for '{resourceType}': remaining {fresh.RemainingSlots}, requested {count}."
            );
        }

        var lease = new QuotaReservationLease
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ResourceType = resourceType,
            ReservedCount = count,
            ConfirmedCount = 0,
            CorrelationKey = correlationKey,
            Status = "Active",
            ExpiresAtUtc = DateTime.UtcNow.Add(
                ttl > TimeSpan.Zero ? ttl : TimeSpan.FromMinutes(30)
            ),
        };

        _db.QuotaReservationLeases.Add(lease);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            _db.Entry(lease).State = EntityState.Detached;
            if (!hasTransaction)
            {
                await _db
                    .QuotaCounters.IgnoreQueryFilters()
                    .Where(q => q.Id == counter.Id && q.TenantId == tenantId && !q.IsDeleted)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(
                                q => q.Reserved,
                                q => q.Reserved >= count ? q.Reserved - count : 0
                            ),
                        CancellationToken.None
                    );
            }

            throw;
        }

        var remainingAfter =
            counter.Max == -1
                ? int.MaxValue
                : Math.Max(0, counter.Max - counter.Used - counter.Reserved - count);

        return new QuotaLeaseOutcome(true, lease.Id, count, remainingAfter, counter.Max, null);
    }

    public async Task ReconcileReservationLeaseAsync(
        Guid leaseId,
        int actualConfirmedCount,
        CancellationToken ct = default
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(actualConfirmedCount);

        var lease = await _db
            .QuotaReservationLeases.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == leaseId && !l.IsDeleted, ct);

        if (lease is null || !lease.TenantId.HasValue)
            return;

        var leaseTenantId = lease.TenantId.Value;

        if (_db.Database.IsRelational() && _db.Database.CurrentTransaction is null)
        {
            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var reconciled = await ReconcileReservationLeaseCoreAsync(
                    lease,
                    leaseTenantId,
                    actualConfirmedCount,
                    hasTransaction: true,
                    ct
                );

                if (reconciled)
                {
                    await tx.CommitAsync(ct);
                }
                else
                {
                    await tx.RollbackAsync(ct);
                }
            });
            return;
        }

        await ReconcileReservationLeaseCoreAsync(
            lease,
            leaseTenantId,
            actualConfirmedCount,
            hasTransaction: _db.Database.CurrentTransaction is not null,
            ct
        );
    }

    private async Task<bool> ReconcileReservationLeaseCoreAsync(
        QuotaReservationLease lease,
        Guid leaseTenantId,
        int actualConfirmedCount,
        bool hasTransaction,
        CancellationToken ct
    )
    {
        var clampedConfirmed = Math.Min(actualConfirmedCount, lease.ReservedCount);
        var now = DateTime.UtcNow;

        // Idempotent transition guard so concurrent retries never double-credit or double-debit
        var transitioned = await _db
            .QuotaReservationLeases.IgnoreQueryFilters()
            .Where(l => l.Id == lease.Id && !l.IsDeleted && l.Status == "Active")
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(l => l.Status, "Reconciled")
                        .SetProperty(l => l.ConfirmedCount, clampedConfirmed)
                        .SetProperty(l => l.ReconciledAtUtc, now),
                ct
            );

        if (transitioned == 0)
            return false;

        try
        {
            var counter = await GetAsync(leaseTenantId, lease.ResourceType, ct);
            if (counter is not null)
            {
                var reservedDelta = lease.ReservedCount;
                var nextModifiedAt = NextVersionStamp(counter.ModifiedAt);
                await _db
                    .QuotaCounters.IgnoreQueryFilters()
                    .Where(q => q.Id == counter.Id && q.TenantId == leaseTenantId && !q.IsDeleted)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(
                                    q => q.Reserved,
                                    q =>
                                        q.Reserved >= reservedDelta ? q.Reserved - reservedDelta : 0
                                )
                                .SetProperty(q => q.Used, q => q.Used + clampedConfirmed)
                                .SetProperty(q => q.ModifiedAt, nextModifiedAt),
                        ct
                    );
            }

            return true;
        }
        catch
        {
            if (!hasTransaction)
            {
                await _db
                    .QuotaReservationLeases.IgnoreQueryFilters()
                    .Where(l => l.Id == lease.Id && l.Status == "Reconciled")
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(l => l.Status, "Active")
                                .SetProperty(l => l.ConfirmedCount, 0)
                                .SetProperty(l => l.ReconciledAtUtc, (DateTime?)null),
                        CancellationToken.None
                    );
            }

            throw;
        }
    }

    public async Task<int> ReleaseExpiredReservationLeasesAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expiredIds = await _db
            .QuotaReservationLeases.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => l.Status == "Active" && !l.IsDeleted && l.ExpiresAtUtc <= now)
            .OrderBy(l => l.ExpiresAtUtc)
            .Take(100)
            .Select(l => new
            {
                l.Id,
                l.TenantId,
                l.ResourceType,
                l.ReservedCount,
            })
            .ToListAsync(ct);

        var releasedCount = 0;
        foreach (var item in expiredIds)
        {
            var transitioned = await _db
                .QuotaReservationLeases.IgnoreQueryFilters()
                .Where(l => l.Id == item.Id && l.Status == "Active")
                .ExecuteUpdateAsync(
                    s =>
                        s.SetProperty(l => l.Status, "Expired")
                            .SetProperty(l => l.ReconciledAtUtc, now),
                    ct
                );

            if (transitioned == 0 || !item.TenantId.HasValue)
                continue;

            var delta = item.ReservedCount;
            await _db
                .QuotaCounters.IgnoreQueryFilters()
                .Where(q =>
                    q.TenantId == item.TenantId.Value
                    && q.ResourceType == item.ResourceType
                    && !q.IsDeleted
                )
                .ExecuteUpdateAsync(
                    s =>
                        s.SetProperty(
                            q => q.Reserved,
                            q => q.Reserved >= delta ? q.Reserved - delta : 0
                        ),
                    ct
                );
            releasedCount++;
        }

        return releasedCount;
    }
}
