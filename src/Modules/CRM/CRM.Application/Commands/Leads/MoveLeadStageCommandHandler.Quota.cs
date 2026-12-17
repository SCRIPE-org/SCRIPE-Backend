using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Workflows;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Quota-safe stage movement and post-commit quota settlement helpers for <see cref="MoveLeadStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveLeadStageCommandHandler
{
    private async Task<Result<CrmLeadDto>> ExecuteStageMoveWithQuotaAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        CrmPipeline? pipeline,
        string currentStageKey,
        CrmPipelineStage? targetStage,
        WorkflowEvaluationResult? workflowEvaluation,
        CancellationToken ct
    )
    {
        var targetStageKey = targetStage?.StageKey ?? request.TargetStageKey.Trim();
        var targetCategory = targetStage?.StatusCategory ?? "in_progress";
        var triggersDealConversion =
            (workflowEvaluation?.TriggersDealConversion ?? false)
            || (targetStage?.TriggerDealConversion ?? false);
        var wasCountedBeforeConversion = lead.Status != LeadStatus.Converted;
        var willBeCountedAfterMove = !lead.WillStageMoveResultInConverted(
            targetStageKey,
            targetCategory,
            triggersDealConversion
        );

        var reservation = default(LeadQuotaReservation);
        if (!wasCountedBeforeConversion && willBeCountedAfterMove)
        {
            var reserveResult = await CrmLeadQuotaSettlementHelper.TryReserveLeadSlotAsync(
                _quotaCounterService,
                tenantId,
                $"crm:lead:stage:{lead.Id:N}:{Guid.NewGuid():N}",
                ct: ct
            );
            if (reserveResult.IsFailure)
                return reserveResult.Error;

            reservation = reserveResult.Value;
        }

        var postCommitActions = new List<Func<CancellationToken, Task>>();
        var committed = false;
        var isNowCounted = wasCountedBeforeConversion;
        Guid? quotaOutboxEventId = null;
        try
        {
            var conversionErr = await TryExecuteTriggeredDealConversionAsync(
                lead,
                request,
                tenantId,
                triggersDealConversion,
                ct
            );
            if (conversionErr is not null)
                return conversionErr;

            lead.MoveWorkflowStage(
                stageKey: targetStageKey,
                statusCategory: targetCategory,
                labelEn: targetStage?.LabelEn ?? targetStageKey,
                labelAr: targetStage?.LabelAr,
                pipelineId: pipeline?.Id,
                stageId: targetStage?.Id,
                triggersDealConversion: triggersDealConversion
            );

            isNowCounted = lead.Status != LeadStatus.Converted;
            quotaOutboxEventId = CrmLeadQuotaSettlementHelper.RecordTransitionEvent(
                lead,
                wasCountedBeforeConversion,
                reservation
            );

            await ExecuteLeadPostActionsAsync(
                lead,
                pipeline,
                currentStageKey,
                targetStage,
                workflowEvaluation,
                tenantId,
                _currentUser.Id ?? Guid.Empty,
                postCommitActions,
                ct
            );

            lead.ModifiedBy = _currentUser.Id;
            lead.ModifiedAt = DateTime.UtcNow;

            await _unitOfWork.SaveChangesAsync(ct);
            committed = true;
        }
        finally
        {
            if (!committed && reservation.Reserved)
            {
                await CrmLeadQuotaSettlementHelper.ReleaseReservationAsync(
                    _quotaCounterService,
                    tenantId,
                    reservation,
                    CancellationToken.None
                );
            }
        }

        if (wasCountedBeforeConversion != isNowCounted || reservation.Reserved)
        {
            await CrmLeadQuotaSettlementHelper.SettleAfterCommitAsync(
                _quotaCounterService,
                _leadRepository,
                tenantId,
                wasCountedBeforeConversion,
                isNowCounted,
                reservation,
                quotaOutboxEventId,
                throwOnFailure: false,
                ct: ct
            );
        }

        foreach (var postAction in postCommitActions)
        {
            await postAction(ct);
        }

        return await MapUpdatedLeadDtoAsync(lead, tenantId, triggersDealConversion, ct);
    }

    private async Task<Error?> TryExecuteTriggeredDealConversionAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        bool triggersDealConversion,
        CancellationToken ct
    )
    {
        if (
            !triggersDealConversion
            || lead.ConvertedOpportunityId.HasValue
            || _opportunityRepository == null
        )
            return null;

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.opportunities.create")
            && !_currentUser.HasPermission("crm.leads.qualify")
        )
        {
            return Error.Forbidden(
                "CRM_DEAL_CONVERSION_FORBIDDEN",
                "You do not have permission to convert leads into deals."
            );
        }

        if (
            await CrmWriteFlsGuard.EnsureSuppliedFieldsAllowedAsync(
                _restrictedFieldsResolver,
                _currentUser,
                "crm.opportunities",
                ct,
                ("estimatedAmount", request.EstimatedValue.HasValue),
                ("title", request.ConvertDealTitle is not null),
                ("currencyCode", request.Currency is not null)
            ) is
            { } oppFlsError
        )
            return oppFlsError;

        return await ExecuteAtomicDealConversionAsync(lead, request, tenantId, ct);
    }
}
