using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Stage resolution, PD-1 contact gate validation, and quota reservation helper for <see cref="CreateOpportunityCommandHandler"/>.
/// </summary>
internal static class CreateOpportunityStageAndContactHelper
{
    public static Result<CrmPipelineStage> ResolveInitialTargetStage(
        CrmPipeline pipeline,
        string? rawTargetStageKey
    )
    {
        var hasExplicitTargetStage = !string.IsNullOrWhiteSpace(rawTargetStageKey);
        var targetStageKey = hasExplicitTargetStage
            ? rawTargetStageKey!.Trim()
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

        return stage;
    }

    public static Error? ValidateProposalContactGate(
        CrmPipeline pipeline,
        CrmPipelineStage stage,
        Guid? canonicalContactId
    )
    {
        var proposalStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        if (
            proposalStage != null
            && stage.SortOrder >= proposalStage.SortOrder
            && !canonicalContactId.HasValue
        )
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_CONTACT_REQUIRED",
                "A verified Customer Account or Contact must be linked before advancing to Proposal, closing Won, or requesting fulfillment."
            );
        }

        return null;
    }

    public static async Task<Result<bool>> TryReserveOpportunityQuotaAsync(
        Guid tenantId,
        IFeatureChecker? featureChecker,
        IQuotaCounterService? quotaCounterService,
        CancellationToken ct
    )
    {
        if (featureChecker is not null)
        {
            var maxOpportunities = await featureChecker.GetLimitAsync(
                tenantId,
                "CRM.MaxOpportunities",
                ct
            );
            if (maxOpportunities == 0)
            {
                return Error.Validation(
                    "CRM_QUOTA_EXCEEDED",
                    "Maximum active opportunities quota reached (0)."
                );
            }
        }

        if (quotaCounterService is not null)
        {
            var reserved = await quotaCounterService.TryReserveSlotAsync(
                tenantId,
                QuotaResourceTypes.CrmOpportunity,
                ct
            );
            if (!reserved)
            {
                return Error.Validation(
                    "CRM_QUOTA_EXCEEDED",
                    "Maximum active opportunities quota reached."
                );
            }
            return true;
        }

        return false;
    }
}
