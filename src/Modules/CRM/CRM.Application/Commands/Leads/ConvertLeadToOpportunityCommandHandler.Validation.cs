using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Pre-requisite validation and stage resolution helpers for <see cref="ConvertLeadToOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
{
    private async Task<
        Result<(CrmLead Lead, CrmPipeline Pipeline, CrmPipelineStage Stage)>
    > ValidateConversionPrerequisitesAsync(
        ConvertLeadToOpportunityCommand request,
        Guid leadId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var lead = await _leadRepository.GetByIdWithTrackingAsync(leadId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var canConvert = await _visibilityPolicy.CanPerformActionOnRecordAsync(
            lead,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            ["crm.opportunities.create", "crm.leads.qualify"],
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canConvert)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        if (lead.Status == LeadStatus.Converted)
        {
            return Error.Conflict("CRM_LEAD_ALREADY_TERMINAL", "Lead has already been converted.");
        }

        if (lead.Status == LeadStatus.Disqualified)
        {
            return Error.Conflict(
                "CRM_LEAD_ALREADY_TERMINAL",
                "Cannot convert a disqualified lead."
            );
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion) && lead.RowVersion != null)
        {
            try
            {
                var expectedBytes = Convert.FromBase64String(request.ExpectedRowVersion);
                if (!expectedBytes.AsSpan().SequenceEqual(lead.RowVersion))
                {
                    return Error.Conflict(
                        "CRM_CONCURRENCY_CONFLICT",
                        "The record was modified by another user. Reload and review changes."
                    );
                }
            }
            catch (FormatException)
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "Invalid expected row version token."
                );
            }
        }

        if (request.EstimatedAmount < 0m)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Estimated amount cannot be negative."
            );
        }

        if (request.TargetCloseDate.HasValue && request.TargetCloseDate.Value.Year <= 1900)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Target close date must be a valid calendar date."
            );
        }

        var pipeline = await _pipelineRepository.EnsureDefaultPipelineAsync(ct);
        var hasExplicitTargetStage = !string.IsNullOrWhiteSpace(request.TargetStageKey);
        var targetStageKey = hasExplicitTargetStage
            ? request.TargetStageKey!.Trim()
            : "default.discovery";

        var stage = hasExplicitTargetStage
            ? pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
            : pipeline
                .Stages.OrderBy(s => s.SortOrder)
                .FirstOrDefault(s =>
                    !string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
                );

        if (
            targetStageKey is "default.closed_won" or "default.closed_lost"
            || (
                stage != null
                && (
                    string.Equals(stage.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                        stage.StatusCategory,
                        "lost",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
            )
        )
        {
            return Error.Validation(
                "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT",
                "Closed Won and Closed Lost are terminal outcomes, not active stages."
            );
        }

        if (stage == null)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                $"Stage '{targetStageKey}' not found in default pipeline."
            );
        }

        return (lead, pipeline, stage);
    }

    private async Task<Error?> EvaluateConvertWorkflowGateAsync(
        CrmLead lead,
        ConvertLeadToOpportunityCommand request,
        CancellationToken ct
    )
    {
        var leadPipeline = lead.PipelineId.HasValue
            ? await _pipelineRepository.GetByIdWithStagesAsync(lead.PipelineId.Value, ct)
            : await _pipelineRepository.GetActivePipelineAsync("lead", ct);
        if (leadPipeline is null || !WorkflowPipelineMapper.HasConfiguredTransitions(leadPipeline))
        {
            return null;
        }

        var fromKey = lead.StageKey
            ?? CrmWorkflowTransitionGuard.MapLeadStatusToCanonicalStageKey(lead.Status);
        var wfResult = await CrmWorkflowTransitionGuard.EvaluateLeadTransitionAsync(
            _workflowEngine,
            lead,
            leadPipeline,
            fromKey,
            "lead.converted",
            null,
            null,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["estimatedAmount"] = request.EstimatedAmount.ToString(
                    System.Globalization.CultureInfo.InvariantCulture
                ),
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
}
