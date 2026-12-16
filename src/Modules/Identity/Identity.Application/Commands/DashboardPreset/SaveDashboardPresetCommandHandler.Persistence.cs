using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Quota-serialized transactional persistence helpers for <see cref="SaveDashboardPresetCommandHandler"/>.
/// </summary>
public sealed partial class SaveDashboardPresetCommandHandler
{
    private async Task<Error?> SaveTenantPresetWithQuotaLockAsync(
        Guid tenantId,
        int maxSaved,
        Identity.Domain.Entities.DashboardPreset preset,
        CancellationToken ct
    )
    {
        var admissionLock = await DashboardPresetQuotaLockHelper.AcquireAsync(
            tenantId,
            _distributedLock,
            ct
        );
        var lockTransferredToTransaction = false;
        var saveCompleted = false;
        try
        {
            if (_unitOfWork.HasActiveTransaction)
            {
                var quotaErr = await ExecuteLockedPresetSaveAsync(tenantId, maxSaved, preset, ct);
                if (quotaErr is not null)
                {
                    return quotaErr;
                }

                saveCompleted = true;
                lockTransferredToTransaction = _unitOfWork.TryDeferDisposalUntilTransactionEnd(
                    admissionLock
                );
                return null;
            }

            var txRes = await _unitOfWork.ExecuteInTransactionAsync<Result>(
                async txCt =>
                    await ExecuteLockedPresetSaveAsync(tenantId, maxSaved, preset, txCt) is { } err
                        ? Result.Failure(err)
                        : Result.Success(),
                ct
            );
            if (txRes.IsFailure)
            {
                return txRes.Error;
            }

            saveCompleted = true;
            return null;
        }
        finally
        {
            if (!lockTransferredToTransaction)
            {
                try
                {
                    await admissionLock.DisposeAsync();
                }
                catch (Exception ex) when (saveCompleted)
                {
                    _logger?.LogWarning(
                        ex,
                        "Failed to release dashboard preset quota admission lock for tenant {TenantId} after preset save succeeded.",
                        tenantId
                    );
                }
            }
        }
    }

    private async Task<Error?> ExecuteLockedPresetSaveAsync(
        Guid tenantId,
        int maxSaved,
        Identity.Domain.Entities.DashboardPreset preset,
        CancellationToken ct
    )
    {
        using var criticalSectionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        criticalSectionCts.CancelAfter(DashboardPresetQuotaLockHelper.CriticalSectionTimeout);
        var lockCt = criticalSectionCts.Token;

        await _tenantRepository.LockTenantForQuotaAsync(tenantId, lockCt);

        if (maxSaved >= 0)
        {
            var currentCount = await _customizationRepo.CountTenantPresetsAsync(tenantId, lockCt);
            if (currentCount >= maxSaved)
            {
                return Error.Forbidden(
                    ErrorCodes.QuotaExceeded,
                    $"Maximum saved dashboard presets quota ({maxSaved}) reached."
                );
            }
        }

        await _customizationRepo.AddDashboardPresetAsync(preset, lockCt);
        await _unitOfWork.SaveChangesAsync(lockCt);
        return null;
    }
}
