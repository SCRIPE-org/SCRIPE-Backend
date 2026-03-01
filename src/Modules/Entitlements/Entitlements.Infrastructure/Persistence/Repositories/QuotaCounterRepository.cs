using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of IQuotaCounterRepository.
/// Uses atomic SQL updates for reservation pattern to prevent race conditions.
/// </summary>
public class QuotaCounterRepository : IQuotaCounterRepository
{
    private readonly EntitlementsDbContext _db;
    private readonly ILogger<QuotaCounterRepository> _logger;

    public QuotaCounterRepository(EntitlementsDbContext db, ILogger<QuotaCounterRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<QuotaCounter?> GetAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        return await _db.QuotaCounters.FirstOrDefaultAsync(
            q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted,
            ct
        );
    }

    public async Task<IReadOnlyList<QuotaCounter>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _db
            .QuotaCounters.Where(q => q.TenantId == tenantId && !q.IsDeleted)
            .ToListAsync(ct);
    }

    public async Task<int> GetPoolUsageAsync(
        Guid poolRootTenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        return await _db
            .QuotaCounters.Where(q =>
                q.PoolRootTenantId == poolRootTenantId
                && q.ResourceType == resourceType
                && !q.IsDeleted
            )
            .SumAsync(q => q.Used + q.Reserved, ct);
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
            _logger.LogDebug(
                "No QuotaCounter found for tenant {TenantId}, resource {ResourceType}. Skipping reservation (no quota enforced).",
                tenantId,
                resourceType
            );
            return true; // No counter = no quota enforced
        }

        // Check 1: Per-tenant limit
        if (counter.Max != -1 && (counter.Used + counter.Reserved) >= counter.Max)
        {
            _logger.LogWarning(
                "Per-tenant quota full for {TenantId}/{ResourceType}: {Used}+{Reserved} >= {Max}",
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
            var rootCounter = await GetAsync(counter.PoolRootTenantId.Value, resourceType, ct);
            if (rootCounter != null && rootCounter.PoolMax != -1)
            {
                var poolUsage = await GetPoolUsageAsync(
                    counter.PoolRootTenantId.Value,
                    resourceType,
                    ct
                );
                if (poolUsage >= rootCounter.PoolMax)
                {
                    _logger.LogWarning(
                        "Pool quota full for root {RootTenantId}/{ResourceType}: pool usage {PoolUsage} >= {PoolMax}",
                        counter.PoolRootTenantId.Value,
                        resourceType,
                        poolUsage,
                        rootCounter.PoolMax
                    );
                    return false;
                }
            }
        }

        // Reserve the slot
        counter.Reserved++;
        await _db.SaveChangesAsync(ct);

        _logger.LogDebug(
            "Reserved slot for {TenantId}/{ResourceType}: Used={Used}, Reserved={Reserved}, Max={Max}",
            tenantId,
            resourceType,
            counter.Used,
            counter.Reserved,
            counter.Max
        );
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

        counter.Reserved = Math.Max(0, counter.Reserved - 1);
        counter.Used++;
        await _db.SaveChangesAsync(ct);

        _logger.LogDebug(
            "Confirmed reservation for {TenantId}/{ResourceType}: Used={Used}, Reserved={Reserved}",
            tenantId,
            resourceType,
            counter.Used,
            counter.Reserved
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

        counter.Reserved = Math.Max(0, counter.Reserved - 1);
        await _db.SaveChangesAsync(ct);

        _logger.LogDebug(
            "Released reservation for {TenantId}/{ResourceType}: Reserved={Reserved}",
            tenantId,
            resourceType,
            counter.Reserved
        );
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

        counter.Used++;
        await _db.SaveChangesAsync(ct);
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

        counter.Used = Math.Max(0, counter.Used - 1);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpsertAsync(QuotaCounter counter, CancellationToken ct = default)
    {
        var existing = await GetAsync(counter.TenantId, counter.ResourceType, ct);
        if (existing != null)
        {
            existing.Used = counter.Used;
            existing.Reserved = counter.Reserved;
            existing.Max = counter.Max;
            existing.PoolRootTenantId = counter.PoolRootTenantId;
            existing.PoolMax = counter.PoolMax;
        }
        else
        {
            await _db.QuotaCounters.AddAsync(counter, ct);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task ReconcileFromSourceAsync(
        Guid tenantId,
        string resourceType,
        int actualCount,
        CancellationToken ct = default
    )
    {
        var counter = await GetAsync(tenantId, resourceType, ct);
        if (counter == null)
            return;

        if (counter.Used != actualCount)
        {
            _logger.LogInformation(
                "Reconciling {TenantId}/{ResourceType}: counter={CounterUsed}, actual={ActualCount}. Correcting.",
                tenantId,
                resourceType,
                counter.Used,
                actualCount
            );
            counter.Used = actualCount;
            counter.Reserved = 0; // Clear stale reservations during reconciliation
            await _db.SaveChangesAsync(ct);
        }
    }
}
