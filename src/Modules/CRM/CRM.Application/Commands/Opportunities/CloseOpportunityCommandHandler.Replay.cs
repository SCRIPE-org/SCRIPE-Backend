using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Outcome state transition, idempotent replay, and payload hashing helpers for <see cref="CloseOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class CloseOpportunityCommandHandler
{
    private async Task<Error?> ApplyOutcomeAndHistoryAsync(
        CrmOpportunity opportunity,
        CloseOpportunityCommand request,
        Guid tenantId,
        Guid callerUserId,
        DateTime closedAtUtc,
        CancellationToken ct
    )
    {
        string toStageKey;
        string toStageLabelEn;
        string toStageLabelAr;
        OpportunityStatus toStatus;
        OpportunityStageTransitionKind transitionKind;

        var pipeline =
            _pipelineRepository != null
                ? await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
                    ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct)
                : null;

        if (request.Outcome == OpportunityStatus.Won)
        {
            if (!opportunity.CanonicalContactId.HasValue)
            {
                return Error.Validation(
                    "CRM_OPPORTUNITY_CONTACT_REQUIRED",
                    "A verified Customer Account or Contact must be linked before advancing to Proposal, closing Won, or requesting fulfillment."
                );
            }

            var tenantSettings =
                _settingsRepository != null
                    ? await _settingsRepository.GetOrCreateTenantSettingsAsync(tenantId, ct)
                    : null;
            var requireCloseNotes = tenantSettings?.RequireCloseNotesOnWin ?? true;
            if (requireCloseNotes && string.IsNullOrWhiteSpace(request.CloseNotes))
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "Close notes are required when closing an opportunity as Won."
                );
            }

            Guid? targetExistingTenantId = null;
            if (!string.IsNullOrWhiteSpace(request.TargetExistingTenantId))
            {
                var decryptedTenant = _idEncryption.TryDecrypt(request.TargetExistingTenantId);
                if (!decryptedTenant.HasValue || decryptedTenant.Value == Guid.Empty)
                {
                    return Error.Validation(
                        "CRM_INVALID_TENANT_ID",
                        "The specified existing workspace tenant ID is invalid."
                    );
                }
                targetExistingTenantId = decryptedTenant.Value;
            }

            var closeNotes = string.IsNullOrWhiteSpace(request.CloseNotes)
                ? string.Empty
                : request.CloseNotes.Trim();

            if (_activityRepository != null)
            {
                var wonActivity = new CrmSalesActivity
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opportunity.Id,
                    CanonicalContactId = opportunity.CanonicalContactId,
                    ActivityKind = SalesActivityKind.ClosedWon,
                    Summary = $"Opportunity Closed Won: {opportunity.Title}",
                    BodyText = closeNotes,
                    ActorUserId = callerUserId,
                    ActorDisplaySnapshot = _currentUser.Username ?? "CRM User",
                    OccurredAtUtc = closedAtUtc,
                    IsActive = true,
                };
                await _activityRepository.AddAsync(wonActivity, ct);
            }

            var doneStage = pipeline?.Stages.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
            );
            toStageKey = doneStage?.StageKey ?? "default.closed_won";
            if (pipeline != null && WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
            {
                var wfResult = await CrmWorkflowTransitionGuard.EvaluateOpportunityTransitionAsync(
                    _workflowEngine,
                    opportunity,
                    pipeline,
                    opportunity.StageKey,
                    toStageKey,
                    closeNotes,
                    _currentUser,
                    _idEncryption,
                    _visibilityPolicy,
                    _activityRepository,
                    _governanceDependencies,
                    ct
                );
                if (wfResult.IsFailure)
                {
                    return wfResult.Error;
                }
            }
            toStageLabelEn = doneStage?.LabelEn ?? "Closed Won";
            toStageLabelAr = doneStage?.LabelAr ?? "مغلقة — رابحة";
            toStatus = OpportunityStatus.Won;
            transitionKind = OpportunityStageTransitionKind.ClosedWon;

            opportunity.CloseWon(
                closeNotes,
                closedAtUtc,
                callerUserId,
                request.DealKind ?? opportunity.DealKind,
                request.HqOutcomeKind,
                targetExistingTenantId,
                request.ApprovalEvidenceRef?.Trim()
            );

            // SCRIPE-758: Snapshot and lock exchange rate metadata on CloseWon
            var checklistDict = new Dictionary<string, object?>();
            if (!string.IsNullOrWhiteSpace(opportunity.ExitChecklistJson))
            {
                try
                {
                    var existing = JsonSerializer.Deserialize<Dictionary<string, object?>>(
                        opportunity.ExitChecklistJson
                    );
                    if (existing != null)
                    {
                        foreach (var kv in existing)
                            checklistDict[kv.Key] = kv.Value;
                    }
                }
                catch (JsonException) { }
            }
            checklistDict["lockedExchangeRateOnWin"] = true;
            checklistDict["exchangeRateLockedAtUtc"] = closedAtUtc.ToString("O");
            checklistDict["lockedCurrencyCode"] = opportunity.CurrencyCode;
            checklistDict["lockedEstimatedAmount"] = opportunity.EstimatedAmount;
            opportunity.ExitChecklistJson = JsonSerializer.Serialize(checklistDict);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.LossReasonCode))
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "Loss reason code is required when closing an opportunity as Lost."
                );
            }

            var lossCode = request.LossReasonCode.Trim();
            if (
                string.Equals(lossCode, "competitor", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(request.CompetitorName)
            )
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "Competitor name is required when closing with loss reason 'competitor'."
                );
            }

            var lostStage = pipeline?.Stages.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
            );
            toStageKey = lostStage?.StageKey ?? "default.closed_lost";
            if (pipeline != null && WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
            {
                var wfResult = await CrmWorkflowTransitionGuard.EvaluateOpportunityTransitionAsync(
                    _workflowEngine,
                    opportunity,
                    pipeline,
                    opportunity.StageKey,
                    toStageKey,
                    request.CloseNotes?.Trim() ?? lossCode,
                    _currentUser,
                    _idEncryption,
                    _visibilityPolicy,
                    _activityRepository,
                    _governanceDependencies,
                    ct
                );
                if (wfResult.IsFailure)
                {
                    return wfResult.Error;
                }
            }
            toStageLabelEn = lostStage?.LabelEn ?? "Closed Lost";
            toStageLabelAr = lostStage?.LabelAr ?? "مغلقة — خاسرة";
            toStatus = OpportunityStatus.Lost;
            transitionKind = OpportunityStageTransitionKind.ClosedLost;

            opportunity.CloseLost(
                lossCode,
                request.CompetitorName?.Trim(),
                closedAtUtc,
                callerUserId,
                request.CloseNotes?.Trim()
            );
        }

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunity.Id,
            PipelineId = opportunity.PipelineId,
            PipelineVersion = 1,
            FromStageKey = opportunity.LastActiveStageKey ?? opportunity.StageKey,
            ToStageKey = toStageKey,
            FromStageLabelEnSnapshot = opportunity.StageLabelEnSnapshot,
            FromStageLabelArSnapshot = opportunity.StageLabelArSnapshot,
            ToStageLabelEnSnapshot = toStageLabelEn,
            ToStageLabelArSnapshot = toStageLabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = toStatus,
            TransitionKind = transitionKind,
            UsedStageOverride = false,
            ActorUserId = callerUserId,
            OccurredAtUtc = closedAtUtc,
        };

        _opportunityRepository.AddStageHistory(history);
        return null;
    }

    private async Task<Result<CrmOpportunityDto>> ReplayFromReceiptAsync(
        CrmIdempotencyReceipt existingReceipt,
        string payloadHash,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
        {
            return CrmIdempotencyHelper.PayloadMismatchError();
        }

        var cached = await _opportunityRepository.GetByIdAsync(opportunityId, ct);
        if (cached == null || cached.IsDeleted || cached.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cached,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        return CrmOpportunityDtoMapper.MapToDto(
            cached,
            replayRestricted,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(CloseOpportunityCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            Outcome = request.Outcome.ToString(),
            DealKind = request.DealKind?.ToString(),
            HqOutcomeKind = request.HqOutcomeKind?.ToString(),
            request.TargetExistingTenantId,
            LossReasonCode = request.LossReasonCode?.Trim(),
            CompetitorName = request.CompetitorName?.Trim(),
            CloseNotes = request.CloseNotes?.Trim(),
            ApprovalEvidenceRef = request.ApprovalEvidenceRef?.Trim(),
            request.ProvisioningTenantName,
            request.ProvisioningTenantCode,
            request.ProvisioningUserEmail,
            request.ProvisioningEditionId,
            request.ProvisioningSubscriptionType,
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
