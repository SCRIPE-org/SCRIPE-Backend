
using Core.Application.Abstractions;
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

    [LoggerMessage(Level = LogLevel.Error, Message = "Error in TryReserveSlotAsync for {TenantId}/{ResourceType}. Allowing through.")]
    private partial void LogTryReserveSlotError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error in ConfirmReservationAsync for {TenantId}/{ResourceType}")]
    private partial void LogConfirmReservationError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error in ReleaseReservationAsync for {TenantId}/{ResourceType}")]
    private partial void LogReleaseReservationError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error in IncrementUsedAsync for {TenantId}/{ResourceType}")]
    private partial void LogIncrementUsedError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error in DecrementUsedAsync for {TenantId}/{ResourceType}")]
    private partial void LogDecrementUsedError(Exception ex, Guid tenantId, string resourceType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error in GetPoolStatusAsync for {TenantId}/{ResourceType}")]
    private partial void LogGetPoolStatusError(Exception ex, Guid tenantId, string resourceType);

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
            return true; // Fail-open: don't block creates if counter system fails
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
            var counter = await repo.GetAsync(tenantId, resourceType, ct);
            if (counter?.PoolRootTenantId == null)
                return null;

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
}
