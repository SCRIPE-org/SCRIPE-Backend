using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Quota-safe qualification, disqualification, and conversion-reversal execution for <see cref="QualifyLeadCommandHandler"/>.
/// </summary>
public sealed partial class QualifyLeadCommandHandler
{
    private async Task<Result<CrmLeadDto>> ExecuteQualifyWithQuotaAsync(
        CrmLead lead,
        QualifyLeadCommand request,
        Guid leadId,
        Guid tenantId,
        Guid callerUserId,
        string idempotencyKeyHash,
        string payloadHash,
        CancellationToken ct
    )
    {
        var isRevertingConverted = lead.Status == LeadStatus.Converted;
        var reservation = default(LeadQuotaReservation);
        if (isRevertingConverted)
        {
            var reserveResult = await CrmLeadQuotaSettlementHelper.TryReserveLeadSlotAsync(
                _governanceDependencies?.QuotaCounterService,
                tenantId,
                $"crm:lead:qualify-revert:{lead.Id:N}:{Guid.NewGuid():N}",
                ct: ct
            );
            if (reserveResult.IsFailure)
                return reserveResult.Error;

            reservation = reserveResult.Value;
        }

        var committed = false;
        Guid? quotaOutboxEventId = null;
        try
        {
            if (isRevertingConverted)
            {
                var revertError = await HandleRevertConversionAsync(
                    lead,
                    request,
                    callerUserId,
                    ct
                );
                if (revertError != null)
                    return revertError;
            }
            else if (
                lead.Status == LeadStatus.Disqualified
                && request.Decision == QualificationDecision.Disqualified
            )
            {
                return Error.Conflict(
                    "CRM_LEAD_ALREADY_TERMINAL",
                    $"Cannot change state of lead in terminal state {lead.Status}."
                );
            }
            else if (request.Decision == QualificationDecision.Disqualified)
            {
                if (string.IsNullOrWhiteSpace(request.DisqualificationReasonCode))
                {
                    return Error.Validation(
                        "CRM_VALIDATION_FAILED",
                        "Disqualification reason code is required when disqualifying a lead."
                    );
                }

                lead.Disqualify(
                    request.DisqualificationReason ?? request.DisqualificationReasonCode,
                    request.DisqualificationReasonCode.Trim()
                );
                lead.QualificationNotes = request.QualificationNotes?.Trim()
                    ?? lead.QualificationNotes;
            }
            else
            {
                lead.Qualify(callerUserId, request.QualificationNotes?.Trim());
            }

            await CrmLeadPipelineStageSyncHelper.TrySynchronizeFromPipelineAsync(
                lead,
                _pipelineRepository,
                ct
            );

            quotaOutboxEventId = isRevertingConverted
                ? CrmLeadQuotaSettlementHelper.RecordTransitionEvent(
                    lead,
                    wasCounted: false,
                    reservation
                )
                : null;

            var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "crm.leads",
                ct
            );
            var dto = CrmLeadDtoMapper.MapToDto(
                lead,
                restrictedFields,
                _idEncryption,
                isReplay: false
            );

            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OperationKey = "crm.leads.qualify",
                IdempotencyKeyHash = idempotencyKeyHash,
                PayloadHash = payloadHash,
                TargetEntityId = lead.Id,
                StatusCode = 200,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
            };

            _idempotencyStore.AddReceipt(receipt);

            var (savedPrimary, winningReceipt, raceError) =
                await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                    _unitOfWork,
                    _idempotencyStore,
                    tenantId,
                    "crm.leads.qualify",
                    idempotencyKeyHash,
                    payloadHash,
                    ct
                );

            if (!savedPrimary)
            {
                if (raceError is not null)
                    return raceError;

                if (winningReceipt is not null)
                    return await BuildReplayResponseAsync(
                        winningReceipt,
                        leadId,
                        tenantId,
                        callerUserId,
                        ct
                    );
            }

            committed = savedPrimary;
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

            return dto;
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
    }
}
