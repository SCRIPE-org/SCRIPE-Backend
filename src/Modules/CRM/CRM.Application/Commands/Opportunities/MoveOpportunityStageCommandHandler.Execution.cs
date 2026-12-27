using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Stage transition execution, history recording, and response finalization for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private async Task<Error?> ExecuteStageChangeAndPostActionsAsync(
        CrmOpportunity opportunity,
        CrmPipeline pipeline,
        CrmPipelineStage targetStage,
        MoveOpportunityStageCommand request,
        string fromStageKey,
        string fromStageLabelEn,
        string? fromStageLabelAr,
        OpportunityStatus fromStatus,
        OpportunityStageTransitionKind transitionKind,
        bool usedOverride,
        string effectiveReason,
        WorkflowEvaluationResult? evalResult,
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        List<Func<CancellationToken, Task>> postCommitActions,
        CancellationToken ct
    )
    {
        var effectivePipelineVersion = pipeline.Version > 0 ? pipeline.Version : 1;
        OpportunityStatus toStatus;

        if (opportunity.IsClosed)
        {
            if (
                !_currentUser.IsSystemProtectedUser
                && !_currentUser.HasPermission("crm.opportunities.reopen")
            )
            {
                return Error.Forbidden(
                    "CRM_REOPEN_FORBIDDEN",
                    "You do not have permission to reopen a closed opportunity."
                );
            }

            opportunity.Reopen(
                targetStage.Id,
                targetStage.StageKey,
                targetStage.LabelEn,
                targetStage.LabelAr,
                effectivePipelineVersion
            );
            toStatus = OpportunityStatus.Open;
            transitionKind = OpportunityStageTransitionKind.Reopened;
        }
        else if (
            string.Equals(targetStage.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (!opportunity.CanonicalContactId.HasValue)
            {
                return Error.Validation(
                    "CRM_OPPORTUNITY_CONTACT_REQUIRED",
                    "A verified Customer Account or Contact must be linked before closing an opportunity as Won."
                );
            }

            var closeNotes = !string.IsNullOrWhiteSpace(request.CloseNotes)
                ? request.CloseNotes.Trim()
                : (
                    !string.IsNullOrWhiteSpace(effectiveReason)
                        ? effectiveReason
                        : "Closed Won via workflow transition"
                );

            if (request.ActualAmount.HasValue && request.ActualAmount.Value > 0)
            {
                opportunity.EstimatedAmount = request.ActualAmount.Value;
            }

            opportunity.StageId = targetStage.Id;
            opportunity.StageKey = targetStage.StageKey;
            opportunity.StageLabelEnSnapshot = targetStage.LabelEn;
            opportunity.StageLabelArSnapshot = targetStage.LabelAr;
            opportunity.PipelineVersionSnapshot = effectivePipelineVersion;

            opportunity.CloseWon(
                closeNotes: closeNotes,
                closedAtUtc: utcNow,
                closedByUserId: callerUserId,
                dealKind: opportunity.DealKind != default
                    ? opportunity.DealKind
                    : DealKind.NewBusiness,
                hqOutcomeKind: null,
                targetExistingTenantId: null,
                approvalEvidenceRef: null
            );
            toStatus = OpportunityStatus.Won;
        }
        else if (
            string.Equals(targetStage.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
        )
        {
            var lossCode = !string.IsNullOrWhiteSpace(request.LossReasonCode)
                ? request.LossReasonCode.Trim()
                : (!string.IsNullOrWhiteSpace(request.Reason) ? request.Reason.Trim() : null);

            if (string.IsNullOrWhiteSpace(lossCode))
            {
                return Error.Validation(
                    "CRM_STAGE_LOSS_REASON_REQUIRED",
                    "A valid loss reason code is required when closing an opportunity as Lost."
                );
            }

            if (
                lossCode.Contains("competitor", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(request.CompetitorName)
            )
            {
                return Error.Validation(
                    "CRM_STAGE_COMPETITOR_REQUIRED",
                    "Competitor name is required when lost to a competitor."
                );
            }

            opportunity.StageId = targetStage.Id;
            opportunity.StageKey = targetStage.StageKey;
            opportunity.StageLabelEnSnapshot = targetStage.LabelEn;
            opportunity.StageLabelArSnapshot = targetStage.LabelAr;
            opportunity.PipelineVersionSnapshot = effectivePipelineVersion;

            opportunity.CloseLost(
                lossReasonCode: lossCode,
                competitorName: request.CompetitorName?.Trim(),
                closedAtUtc: utcNow,
                closedByUserId: callerUserId,
                closeNotes: request.CloseNotes?.Trim() ?? effectiveReason
            );
            toStatus = OpportunityStatus.Lost;
        }
        else
        {
            opportunity.MoveStage(
                targetStage.Id,
                targetStage.StageKey,
                targetStage.LabelEn,
                targetStage.LabelAr,
                effectivePipelineVersion
            );
            toStatus = OpportunityStatus.Open;
        }

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunity.Id,
            PipelineId = pipeline.Id,
            PipelineVersion = effectivePipelineVersion,
            FromStageKey = fromStageKey,
            ToStageKey = targetStage.StageKey,
            FromStageLabelEnSnapshot = fromStageLabelEn,
            FromStageLabelArSnapshot = fromStageLabelAr,
            ToStageLabelEnSnapshot = targetStage.LabelEn,
            ToStageLabelArSnapshot = targetStage.LabelAr,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            TransitionKind = transitionKind,
            UsedStageOverride = usedOverride,
            Reason = effectiveReason,
            ActorUserId = callerUserId,
            OccurredAtUtc = utcNow,
        };

        _opportunityRepository.AddStageHistory(history);

        await ExecuteWorkflowPostActionsAsync(
            opportunity,
            pipeline,
            fromStageKey,
            targetStage,
            evalResult,
            tenantId,
            callerUserId,
            utcNow,
            postCommitActions,
            ct
        );

        await AppendStageMovedActivityIfEnabledAsync(
            opportunity,
            targetStage,
            fromStageKey,
            fromStageLabelEn,
            transitionKind,
            usedOverride,
            effectiveReason,
            request,
            tenantId,
            callerUserId,
            utcNow,
            evalResult,
            ct
        );

        return null;
    }

    private async Task<Result<CrmOpportunityDto>> FinalizeOpportunityResponseAsync(
        CrmOpportunity opportunity,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        string idempotencyKeyHash,
        string payloadHash,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var displayNames = await CrmDisplayNameResolutionHelper.ResolveForOpportunitiesAsync(
            tenantId,
            [opportunity],
            _contactReadService,
            _accountContactRefRepository,
            _opportunityRepository,
            _tenantUserLookupReader,
            null,
            ct
        );
        var dto = CrmOpportunityDtoMapper.MapToDto(
            opportunity,
            restrictedFields,
            _idEncryption,
            isReplay: false,
            displayNames.GetValueOrDefault(opportunity.Id)
        );

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OperationKey = OperationKey,
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = opportunity.Id,
            StatusCode = 200,
            ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
            ExpiresAtUtc = utcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var raceResult = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId,
            OperationKey,
            idempotencyKeyHash,
            payloadHash,
            winningReceipt =>
                ReplayFromReceiptAsync(
                    winningReceipt,
                    payloadHash,
                    opportunityId,
                    tenantId,
                    callerUserId,
                    ct
                ),
            ct
        );

        if (raceResult.HasValue)
        {
            return raceResult.Value;
        }

        return dto;
    }
}
