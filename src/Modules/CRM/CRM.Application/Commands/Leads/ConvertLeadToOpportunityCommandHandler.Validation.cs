using Core.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Pre-requisite validation and stage resolution helpers for <see cref="ConvertLeadToOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
{
    private async Task<Result<(CrmLead Lead, CrmPipeline Pipeline, CrmPipelineStage Stage)>> ValidateConversionPrerequisitesAsync(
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

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canView)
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

        var pipeline = await _pipelineRepository.EnsureDefaultPipelineAsync(ct);
        var hasExplicitTargetStage = !string.IsNullOrWhiteSpace(request.TargetStageKey);
        var targetStageKey = hasExplicitTargetStage
            ? request.TargetStageKey!.Trim()
            : "default.discovery";

        if (targetStageKey is "default.closed_won" or "default.closed_lost")
        {
            return Error.Validation(
                "CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT",
                "Closed Won and Closed Lost are terminal outcomes, not active stages."
            );
        }

        var stage = hasExplicitTargetStage
            ? pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
            : (
                pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
                ?? pipeline.Stages.OrderBy(s => s.SortOrder).FirstOrDefault()
            );

        if (stage == null)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                $"Stage '{targetStageKey}' not found in default pipeline."
            );
        }

        return (lead, pipeline, stage);
    }
}
