using Core.Application.Abstractions;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Post-commit CAS standing-quota settlement and Outbox/Inbox idempotency completion helpers
/// for <see cref="CrmLeadQuotaSettlementHelper"/>.
/// </summary>
internal static partial class CrmLeadQuotaSettlementHelper
{
    public static async Task SettleAfterCommitAsync(
        IQuotaCounterService? quotaCounterService,
        ICrmLeadRepository leadRepository,
        Guid tenantId,
        bool wasCounted,
        bool isNowCounted,
        LeadQuotaReservation reservation,
        Guid? outboxEventId,
        bool throwOnFailure,
        CancellationToken ct = default
    )
    {
        if (quotaCounterService is null)
            return;

        if (wasCounted == isNowCounted)
        {
            await ReleaseReservationAsync(quotaCounterService, tenantId, reservation, ct);
            return;
        }

        var gate = TenantLocks.GetOrAdd(tenantId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (
                outboxEventId.HasValue
                && await leadRepository.HasQuotaSettlementCompletedAsync(
                    outboxEventId.Value,
                    QuotaSettlementHandlerName,
                    ct
                )
            )
            {
                return;
            }

            var leaseToClose = reservation.LeaseId;
            var releaseLegacy = reservation.IsLegacyHold;
            var useLegacyFallback = false;

            for (var attempt = 0; attempt < MaxCasSyncRetries; attempt++)
            {
                var authoritativeUsed = await leadRepository.CountActiveNonConvertedForTenantAsync(
                    tenantId,
                    ct
                );
                if (!authoritativeUsed.HasValue)
                {
                    useLegacyFallback = true;
                    break;
                }

                var expectedStamp = await quotaCounterService.GetStandingQuotaVersionStampAsync(
                    tenantId,
                    QuotaResourceTypes.CrmLead,
                    ct
                );
                authoritativeUsed = await leadRepository.CountActiveNonConvertedForTenantAsync(
                    tenantId,
                    ct
                );
                if (!authoritativeUsed.HasValue)
                {
                    useLegacyFallback = true;
                    break;
                }

                var status = await quotaCounterService.TrySynchronizeStandingQuotaAsync(
                    tenantId,
                    QuotaResourceTypes.CrmLead,
                    authoritativeUsed.Value,
                    leaseId: leaseToClose,
                    releaseLegacyReservation: releaseLegacy,
                    expectedStamp: expectedStamp,
                    ct: ct
                );

                if (status is null)
                {
                    useLegacyFallback = true;
                    break;
                }

                if (status == StandingQuotaSyncStatus.Applied)
                {
                    await MarkSettledBestEffortAsync(leadRepository, outboxEventId, ct);
                    return;
                }

                if (status == StandingQuotaSyncStatus.StaleConflict)
                    continue;

                if (throwOnFailure)
                    throw new InvalidOperationException(
                        $"CRM.MaxLeads standing quota settlement failed for tenant {tenantId}."
                    );

                return;
            }

            if (!useLegacyFallback)
            {
                if (throwOnFailure)
                    throw new InvalidOperationException(
                        $"CRM.MaxLeads standing quota settlement exceeded CAS retries for tenant {tenantId}."
                    );
                return;
            }

            await ExecuteLegacyFallbackAsync(
                quotaCounterService,
                leadRepository,
                tenantId,
                wasCounted,
                isNowCounted,
                reservation,
                outboxEventId,
                throwOnFailure,
                ct
            );
        }
        finally
        {
            gate.Release();
        }
    }

    private static async Task ExecuteLegacyFallbackAsync(
        IQuotaCounterService quotaCounterService,
        ICrmLeadRepository leadRepository,
        Guid tenantId,
        bool wasCounted,
        bool isNowCounted,
        LeadQuotaReservation reservation,
        Guid? outboxEventId,
        bool throwOnFailure,
        CancellationToken ct
    )
    {
        try
        {
            if (!wasCounted && isNowCounted)
            {
                if (reservation.LeaseId.HasValue)
                {
                    await quotaCounterService.ReconcileReservationLeaseAsync(
                        reservation.LeaseId.Value,
                        actualConfirmedCount: 1,
                        ct: ct
                    );
                }
                else if (reservation.IsLegacyHold)
                {
                    await quotaCounterService.ConfirmReservationAsync(
                        tenantId,
                        QuotaResourceTypes.CrmLead,
                        ct
                    );
                }
                else
                {
                    await quotaCounterService.IncrementUsedAsync(
                        tenantId,
                        QuotaResourceTypes.CrmLead,
                        ct
                    );
                }
            }
            else if (wasCounted && !isNowCounted)
            {
                await quotaCounterService.DecrementUsedAsync(
                    tenantId,
                    QuotaResourceTypes.CrmLead,
                    ct
                );
            }

            await MarkSettledBestEffortAsync(leadRepository, outboxEventId, ct);
        }
        catch when (!throwOnFailure)
        {
            // Leave OutboxMessage unprocessed for OutboxProcessorJob recovery.
        }
    }

    private static async Task MarkSettledBestEffortAsync(
        ICrmLeadRepository leadRepository,
        Guid? outboxEventId,
        CancellationToken ct
    )
    {
        if (!outboxEventId.HasValue || outboxEventId.Value == Guid.Empty)
            return;

        await leadRepository.MarkQuotaSettlementCompletedAsync(
            outboxEventId.Value,
            QuotaSettlementHandlerName,
            ct
        );
    }
}
