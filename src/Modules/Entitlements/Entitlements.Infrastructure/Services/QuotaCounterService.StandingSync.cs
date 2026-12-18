using Core.Application.Abstractions;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Standing quota synchronization methods for <see cref="QuotaCounterService"/>.
/// </summary>
public partial class QuotaCounterService
{
    /// <inheritdoc />
    public async Task<StandingQuotaStamp?> GetStandingQuotaVersionStampAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            var (exists, modifiedAtUtc) = await repo.GetStandingVersionStampAsync(
                tenantId,
                resourceType,
                ct
            );
            return new StandingQuotaStamp(exists, modifiedAtUtc);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error reading standing quota version stamp for {TenantId}/{ResourceType}",
                tenantId,
                resourceType
            );
            return new StandingQuotaStamp(false, null);
        }
    }

    /// <inheritdoc />
    public async Task<StandingQuotaSyncStatus?> TrySynchronizeStandingQuotaAsync(
        Guid tenantId,
        string resourceType,
        int? authoritativeUsedCount,
        Guid? leaseId = null,
        bool releaseLegacyReservation = false,
        StandingQuotaStamp? expectedStamp = null,
        CancellationToken ct = default
    )
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IQuotaCounterRepository>();
            var outcome = await repo.TrySynchronizeStandingQuotaAsync(
                tenantId,
                resourceType,
                authoritativeUsedCount,
                leaseId,
                releaseLegacyReservation,
                enforceVersionStamp: expectedStamp?.Exists ?? false,
                expectedModifiedAtUtc: expectedStamp?.ModifiedAtUtc,
                ct: ct
            );

            return outcome == QuotaStandingSyncOutcome.StaleConflict
                ? StandingQuotaSyncStatus.StaleConflict
                : StandingQuotaSyncStatus.Applied;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error synchronizing standing quota for {TenantId}/{ResourceType} (LeaseId={LeaseId})",
                tenantId,
                resourceType,
                leaseId
            );
            return StandingQuotaSyncStatus.Failed;
        }
    }
}
