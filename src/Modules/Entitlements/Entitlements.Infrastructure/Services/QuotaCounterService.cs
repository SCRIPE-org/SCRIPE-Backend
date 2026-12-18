using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Real implementation of IQuotaCounterService backed by the QuotaCounter table.
/// Replaces NoOpQuotaCounterService when the Entitlements module is deployed.
/// Delegates to IQuotaCounterRepository for all operations.
/// </summary>
public sealed partial class QuotaCounterService : IQuotaCounterService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<QuotaCounterService> _logger;

    public QuotaCounterService(
        IServiceProvider serviceProvider,
        ILogger<QuotaCounterService> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Error in TryReserveSlotAsync for {TenantId}/{ResourceType}. Refusing the reservation (fail-closed)."
    )]
    private partial void LogTryReserveSlotError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Error in ConfirmReservationAsync for {TenantId}/{ResourceType}"
    )]
    private partial void LogConfirmReservationError(
        Exception ex,
        Guid tenantId,
        string resourceType
    );

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Error in ReleaseReservationAsync for {TenantId}/{ResourceType}"
    )]
    private partial void LogReleaseReservationError(
        Exception ex,
        Guid tenantId,
        string resourceType
    );

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Error in IncrementUsedAsync for {TenantId}/{ResourceType}"
    )]
    private partial void LogIncrementUsedError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Error in DecrementUsedAsync for {TenantId}/{ResourceType}"
    )]
    private partial void LogDecrementUsedError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Error in GetPoolStatusAsync for {TenantId}/{ResourceType}"
    )]
    private partial void LogGetPoolStatusError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Error in ReconcileAsync for {TenantId}/{ResourceType}. The counter remains as it was; the next sweep will retry."
    )]
    private partial void LogReconcileError(Exception ex, Guid tenantId, string resourceType);

    public async Task<bool> TryReserveSlotAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            return await repo.TryReserveSlotAsync(tenantId, resourceType, ct);
        }
        catch (Exception ex)
        {
            LogTryReserveSlotError(ex, tenantId, resourceType);

            // Fail CLOSED (D-Q3, VEN-01A). This previously returned true, so any transient fault in
            // the counter subsystem silently disabled quota enforcement entirely — a fence that
            // opens under load is not a fence, and the failure was invisible except in logs.
            //
            // Accepted consequence: an Entitlements outage blocks creates rather than granting
            // unlimited ones. That is the correct trade for a commercial limit, and it matches
            // D-25's fail-closed posture for cross-module readers.
            //
            // "Entitlements is not deployed" is a DIFFERENT condition and still permits the create:
            // it is served by NoOpQuotaCounterService, not by this catch. The two must not merge.
            return false;
        }
    }

    public async Task ConfirmReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            await repo.ConfirmReservationAsync(tenantId, resourceType, ct);
        }
        catch (Exception ex)
        {
            LogConfirmReservationError(ex, tenantId, resourceType);
        }
    }

    public async Task ReleaseReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            await repo.ReleaseReservationAsync(tenantId, resourceType, ct);
        }
        catch (Exception ex)
        {
            LogReleaseReservationError(ex, tenantId, resourceType);
        }
    }

    public async Task IncrementUsedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            await repo.IncrementUsedAsync(tenantId, resourceType, ct);
        }
        catch (Exception ex)
        {
            LogIncrementUsedError(ex, tenantId, resourceType);
        }
    }

    public async Task DecrementUsedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            await repo.DecrementUsedAsync(tenantId, resourceType, ct);
        }
        catch (Exception ex)
        {
            LogDecrementUsedError(ex, tenantId, resourceType);
        }
    }

    public async Task<bool> ReconcileAsync(
        Guid tenantId,
        string resourceType,
        int used,
        int reserved,
        DateTime periodStartUtc,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            return await repo.ReconcileAsync(
                    tenantId,
                    resourceType,
                    used,
                    reserved,
                    periodStartUtc,
                    ct
                ) > 0;
        }
        catch (Exception ex)
        {
            // Swallowed rather than fail-closed (contrast TryReserveSlotAsync, D-Q3): reconciliation
            // is a repair pass, not a fence. A failed repair leaves the counter exactly as drifted as
            // it already was, and the next sweep retries — whereas throwing would abort a batch that
            // may still have many other tenants to correct.
            LogReconcileError(ex, tenantId, resourceType);
            return false;
        }
    }

    public async Task<QuotaPoolStatus?> GetPoolStatusAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            var rlsElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();
            var counter = await repo.GetAsync(tenantId, resourceType, ct);
            if (counter?.PoolRootTenantId == null)
                return null;

            using var rlsScope = rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "QuotaCounterService.GetPoolStatusAsync"
            );

            var rootCounter = await repo.GetAsync(counter.PoolRootTenantId.Value, resourceType, ct);
            if (rootCounter == null || rootCounter.PoolMax == -1)
                return null;

            var poolUsage = await repo.GetPoolUsageAsync(
                counter.PoolRootTenantId.Value,
                resourceType,
                ct
            );
            return new QuotaPoolStatus(poolUsage, rootCounter.PoolMax);
        }
        catch (Exception ex)
        {
            LogGetPoolStatusError(ex, tenantId, resourceType);
            return null;
        }
    }

    public async Task<QuotaReservationLeaseResult> TryReserveSlotsAsync(
        Guid tenantId,
        string resourceType,
        int count,
        TimeSpan ttl,
        string correlationKey,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            var outcome = await repo.TryReserveSlotsAsync(
                tenantId,
                resourceType,
                count,
                ttl,
                correlationKey,
                ct
            );
            return new QuotaReservationLeaseResult(
                outcome.Allowed,
                outcome.LeaseId,
                outcome.ReservedCount,
                outcome.RemainingAfter,
                outcome.MaxLimit,
                outcome.DenialReason
            );
        }
        catch (Exception ex)
        {
            LogTryReserveSlotError(ex, tenantId, resourceType);
            return new QuotaReservationLeaseResult(
                false,
                null,
                0,
                0,
                0,
                "Quota verification failed (fail-closed)."
            );
        }
    }

    public async Task ReconcileReservationLeaseAsync(
        Guid leaseId,
        int actualConfirmedCount,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            await repo.ReconcileReservationLeaseAsync(leaseId, actualConfirmedCount, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reconciling QuotaReservationLease {LeaseId}", leaseId);
        }
    }

    public async Task<int> ReleaseExpiredReservationLeasesAsync(CancellationToken ct = default)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            return await repo.ReleaseExpiredReservationLeasesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error releasing expired QuotaReservationLeases");
            return 0;
        }
    }

    public async Task<QuotaStatusSnapshot> GetQuotaStatusAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            var snap = await repo.GetQuotaStatusAsync(tenantId, resourceType, ct);
            return new QuotaStatusSnapshot(
                snap.IsEnforced,
                snap.Used,
                snap.Reserved,
                snap.MaxLimit,
                snap.RemainingSlots,
                snap.PoolRootTenantId,
                snap.PoolMax,
                snap.PoolUsage
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error reading quota status for {TenantId}/{ResourceType}",
                tenantId,
                resourceType
            );
            return new QuotaStatusSnapshot(true, 0, 0, 0, 0, IsLookupFailure: true);
        }
    }

    public async Task<IReadOnlyDictionary<
        string,
        QuotaStatusSnapshot
    >?> GetQuotaStatusesByTenantAsync(
        Guid tenantId,
        IReadOnlyCollection<string>? resourceTypes = null,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            var snapshots = await repo.GetQuotaStatusesAsync(tenantId, resourceTypes, ct);
            if (snapshots is null)
            {
                return null;
            }

            var mapped = new Dictionary<string, QuotaStatusSnapshot>(
                snapshots.Count,
                StringComparer.OrdinalIgnoreCase
            );
            foreach (var (key, snap) in snapshots)
            {
                mapped[key] = new QuotaStatusSnapshot(
                    snap.IsEnforced,
                    snap.Used,
                    snap.Reserved,
                    snap.MaxLimit,
                    snap.RemainingSlots,
                    snap.PoolRootTenantId,
                    snap.PoolMax,
                    snap.PoolUsage
                );
            }

            return mapped;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error reading batched quota statuses for tenant {TenantId}",
                tenantId
            );
            return null;
        }
    }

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

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            await repo.EnsureCounterAsync(tenantId, resourceType, maxLimit, currentUsed, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error in EnsureCounterAsync for {TenantId}/{ResourceType} (Max={MaxLimit}, Used={CurrentUsed})",
                tenantId,
                resourceType,
                maxLimit,
                currentUsed
            );

            // Finite quotas (Max >= 0) must fail closed on provisioning errors rather than
            // leaving TryReserveSlotsAsync to interpret a missing counter as unlimited (-1).
            if (maxLimit >= 0)
            {
                throw;
            }
        }
    }
}
