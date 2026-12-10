using System.Text.Json;
using Core.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Reversion, replay, and payload hashing helpers for <see cref="QualifyLeadCommandHandler"/>.
/// </summary>
public sealed partial class QualifyLeadCommandHandler
{
    private async Task<Error?> HandleRevertConversionAsync(
        CrmLead lead,
        QualifyLeadCommand request,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (_opportunityRepository == null && lead.ConvertedOpportunityId.HasValue)
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_TERMINAL",
                $"Cannot change state of lead in terminal state {lead.Status}."
            );
        }

        if (
            request.Decision == QualificationDecision.Disqualified
            && string.IsNullOrWhiteSpace(request.DisqualificationReasonCode)
        )
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Disqualification reason code is required when disqualifying a lead."
            );
        }

        if (lead.ConvertedOpportunityId.HasValue && _opportunityRepository != null)
        {
            var opportunity = await _opportunityRepository.GetByIdWithTrackingAsync(
                lead.ConvertedOpportunityId.Value,
                ct
            ) ?? await _opportunityRepository.GetByIdAsync(lead.ConvertedOpportunityId.Value, ct);
            if (opportunity != null && !opportunity.IsDeleted)
            {
                var pipeline =
                    _pipelineRepository != null
                        ? (
                            await _pipelineRepository.GetByIdWithStagesAsync(
                                opportunity.PipelineId,
                                ct
                            ) ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct)
                        )
                        : null;
                var orderedStages = pipeline?.Stages.OrderBy(s => s.SortOrder).ToList();
                var initialStageKey = orderedStages?.FirstOrDefault()?.StageKey
                    ?? "default.discovery";
                var isAtInitialStage = string.Equals(
                    opportunity.StageKey,
                    initialStageKey,
                    StringComparison.OrdinalIgnoreCase
                );

                if (opportunity.Status != OpportunityStatus.Open || !isAtInitialStage)
                {
                    return Error.Conflict(
                        "CRM_LEAD_CONVERTED_DEAL_PROGRESSED",
                        $"Cannot revert lead from Converted because the linked deal '{opportunity.Title}' has already progressed to stage '{opportunity.StageLabelEnSnapshot}' ({opportunity.Status})."
                    );
                }

                opportunity.IsDeleted = true;
                opportunity.AdvanceRowVersion();
            }
        }

        var targetStatus =
            request.Decision == QualificationDecision.Disqualified
                ? LeadStatus.Disqualified
                : LeadStatus.Qualified;
        lead.RevertConversion(
            targetStatus,
            callerUserId,
            request.QualificationNotes?.Trim(),
            request.DisqualificationReason ?? request.DisqualificationReasonCode,
            request.DisqualificationReasonCode?.Trim()
        );

        return null;
    }

    private async Task<Error?> EvaluateQualifyWorkflowGateAsync(
        CrmLead lead,
        QualifyLeadCommand request,
        CancellationToken ct
    )
    {
        if (_pipelineRepository is null)
        {
            return null;
        }

        var leadPipeline = lead.PipelineId.HasValue
            ? await _pipelineRepository.GetByIdWithStagesAsync(lead.PipelineId.Value, ct)
            : await _pipelineRepository.GetActivePipelineAsync("lead", ct);
        if (leadPipeline is null || !WorkflowPipelineMapper.HasConfiguredTransitions(leadPipeline))
        {
            return null;
        }

        var targetStatus =
            request.Decision == QualificationDecision.Disqualified
                ? LeadStatus.Disqualified
                : LeadStatus.Qualified;
        var fromKey = lead.StageKey
            ?? CrmWorkflowTransitionGuard.MapLeadStatusToCanonicalStageKey(lead.Status);
        var targetKey = CrmWorkflowTransitionGuard.MapLeadStatusToCanonicalStageKey(targetStatus);
        if (string.Equals(fromKey, targetKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var wfResult = await CrmWorkflowTransitionGuard.EvaluateLeadTransitionAsync(
            _workflowEngine,
            lead,
            leadPipeline,
            fromKey,
            targetKey,
            request.DisqualificationReason ?? request.QualificationNotes,
            request.QualificationNotes,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["qualificationNotes"] = request.QualificationNotes ?? string.Empty,
                ["disqualificationReasonCode"] = request.DisqualificationReasonCode ?? string.Empty,
            },
            [fromKey],
            true,
            _currentUser,
            _idEncryption,
            _visibilityPolicy,
            _governanceDependencies,
            ct
        );
        return wfResult.IsFailure ? wfResult.Error : null;
    }

    private async Task<Result<CrmLeadDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt existingReceipt,
        Guid leadId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var cachedLead = await _leadRepository.GetByIdAsync(leadId, ct);
        if (cachedLead == null || cachedLead.IsDeleted || cachedLead.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cachedLead,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        return CrmLeadDtoMapper.MapToDto(
            cachedLead,
            replayRestricted,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(QualifyLeadCommand request)
    {
        var canonical = new
        {
            request.LeadId,
            Decision = request.Decision.ToString(),
            DisqualificationReasonCode = request.DisqualificationReasonCode?.Trim(),
            DisqualificationReason = request.DisqualificationReason?.Trim(),
            QualificationNotes = request.QualificationNotes?.Trim(),
        };
        var json = JsonSerializer.Serialize(canonical);
        return CRM.Application.Common.CrmIdempotencyHelper.ComputeSha256(json);
    }
}
