using Core.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Pipeline stage resolution and initial validation for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private static (
        CrmPipelineStage? TargetStage,
        CrmPipelineStage? CurrentStage,
        string EffectiveFromStageKey,
        Error? Error
    ) ResolveStages(CrmPipeline pipeline, CrmOpportunity opportunity, string targetStageKey)
    {
        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var targetStage = ResolveTargetStage(stages, targetStageKey);
        if (targetStage == null)
        {
            return (
                null,
                null,
                string.Empty,
                Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    $"Target stage '{targetStageKey}' does not exist in pipeline."
                )
            );
        }

        if (opportunity.IsClosed && targetStage.IsTerminalOutcome())
        {
            return (
                null,
                null,
                string.Empty,
                Error.Validation(
                    "CRM_OPPORTUNITY_CLOSED",
                    "Opportunity is already closed in a terminal outcome."
                )
            );
        }

        var currentStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, opportunity.StageKey, StringComparison.OrdinalIgnoreCase)
        );

        var effectiveFromStageKey = opportunity.StageKey;
        if (currentStage == null)
        {
            if (
                opportunity.Status == OpportunityStatus.Won
                || string.Equals(
                    opportunity.StageKey,
                    "terminal-won",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                currentStage = stages.FirstOrDefault(s =>
                    string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                );
                effectiveFromStageKey = currentStage?.StageKey ?? "default.closed_won";
            }
            else if (
                opportunity.Status == OpportunityStatus.Lost
                || string.Equals(
                    opportunity.StageKey,
                    "terminal-lost",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                currentStage = stages.FirstOrDefault(s =>
                    string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
                );
                effectiveFromStageKey = currentStage?.StageKey ?? "default.closed_lost";
            }
            else
            {
                currentStage = stages.FirstOrDefault();
                effectiveFromStageKey = currentStage?.StageKey ?? opportunity.StageKey;
            }
        }

        return (targetStage, currentStage, effectiveFromStageKey, null);
    }
}
