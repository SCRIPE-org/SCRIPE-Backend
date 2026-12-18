using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Quota-safe conversion reversal and persistence execution helpers for <see cref="UpdateLeadCommandHandler"/>.
/// </summary>
public sealed partial class UpdateLeadCommandHandler
{
    private async Task<Result<CrmLeadDto>> ValidateConcurrencyAndExecuteAsync(
        CrmLead lead,
        UpdateLeadCommand request,
        Guid decryptedId,
        Guid tenantId,
        Guid callerUserId,
        bool isRevertingConverted,
        string keyHash,
        string payloadHash,
        CancellationToken ct
    )
    {
        var currentBase64 =
            lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;
        if (!string.Equals(currentBase64, request.ExpectedRowVersion, StringComparison.Ordinal))
        {
            return Error.Conflict(
                "CRM_CONCURRENCY_CONFLICT",
                "The lead was modified by another operation."
            );
        }

        if (await EvaluateLeadStatusWorkflowGateAsync(lead, request, ct) is { } wfGateErr)
        {
            return wfGateErr;
        }

        return await ExecuteUpdateWithQuotaAsync(
            lead,
            request,
            decryptedId,
            tenantId,
            callerUserId,
            isRevertingConverted,
            keyHash,
            payloadHash,
            ct
        );
    }

    private async Task<Result<CrmLeadDto>> ExecuteUpdateWithQuotaAsync(
        CrmLead lead,
        UpdateLeadCommand request,
        Guid decryptedId,
        Guid tenantId,
        Guid callerUserId,
        bool isRevertingConverted,
        string keyHash,
        string payloadHash,
        CancellationToken ct
    )
    {
        var reservation = default(LeadQuotaReservation);
        if (isRevertingConverted)
        {
            var reserveResult = await CrmLeadQuotaSettlementHelper.TryReserveLeadSlotAsync(
                _governanceDependencies?.QuotaCounterService,
                tenantId,
                $"crm:lead:update-revert:{lead.Id:N}:{Guid.NewGuid():N}",
                ct: ct
            );
            if (reserveResult.IsFailure)
            {
                return reserveResult.Error;
            }

            reservation = reserveResult.Value;
        }

        Result<CrmLeadDto>? outcome = null;
        var committed = false;
        Guid? quotaOutboxEventId = null;
        var wasCounted = !isRevertingConverted && lead.Status != LeadStatus.Converted;
        try
        {
            if (
                isRevertingConverted
                && lead.ConvertedOpportunityId.HasValue
                && _opportunityRepository != null
            )
            {
                var revertError = await TryRollbackConvertedOpportunityAsync(
                    lead.ConvertedOpportunityId.Value,
                    ct
                );
                if (revertError is not null)
                {
                    return revertError;
                }
            }

            ApplyLeadFieldMutations(lead, request, callerUserId, isRevertingConverted);
            if (request.TargetStatus.HasValue || request.MarkWorking || isRevertingConverted)
            {
                await CrmLeadPipelineStageSyncHelper.TrySynchronizeFromPipelineAsync(
                    lead,
                    _pipelineRepository,
                    ct
                );
            }

            quotaOutboxEventId = isRevertingConverted
                ? CrmLeadQuotaSettlementHelper.RecordTransitionEvent(lead, wasCounted, reservation)
                : null;

            outcome = await PersistLeadUpdateAndBuildResponseAsync(
                lead,
                decryptedId,
                tenantId,
                keyHash,
                payloadHash,
                ct
            );

            committed = outcome.IsSuccess && !outcome.Value.IsReplay;
        }
        finally
        {
            if (!committed && reservation.Reserved)
            {
                await CrmLeadQuotaSettlementHelper.ReleaseReservationAsync(
                    _governanceDependencies?.QuotaCounterService,
                    tenantId,
                    reservation,
                    CancellationToken.None
                );
            }
        }

        if (committed && isRevertingConverted)
        {
            await CrmLeadQuotaSettlementHelper.SettleAfterCommitAsync(
                _governanceDependencies?.QuotaCounterService,
                _leadRepository,
                tenantId,
                wasCounted: false,
                isNowCounted: lead.Status != LeadStatus.Converted,
                reservation: reservation,
                outboxEventId: quotaOutboxEventId,
                throwOnFailure: false,
                ct: ct
            );
        }

        return outcome;
    }
}
