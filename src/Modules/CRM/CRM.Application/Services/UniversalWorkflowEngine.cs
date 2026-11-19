using CRM.Application.Abstractions;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Deterministic implementation of <see cref="IWorkflowEngine"/> supporting 2..N stages,
/// multi-source transitions, Safe Status Replacement, and the 4-Category Rule Catalog (`SCRIPE-751` / `SCRIPE-767`).
/// </summary>
public sealed partial class UniversalWorkflowEngine : IWorkflowEngine
{
    /// <inheritdoc />
    public WorkflowEvaluationResult EvaluateTransition(
        WorkflowDefinitionSpec workflow,
        WorkflowEvaluationContext context
    )
    {
        var fromStage = workflow.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, context.CurrentStageKey, StringComparison.OrdinalIgnoreCase)
        );
        var toStage = workflow.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, context.TargetStageKey, StringComparison.OrdinalIgnoreCase)
        );

        if (toStage is null)
        {
            return Blocked(
                "CRM_WORKFLOW_TARGET_NOT_FOUND",
                $"Target stage '{context.TargetStageKey}' does not exist in workflow '{workflow.NameEn}'.",
                null,
                null,
                false
            );
        }

        var isBackward = fromStage is not null && toStage.SortOrder < fromStage.SortOrder;

        // 0. Explicit Transition Selection (by TransitionId or Name if provided by caller)
        var explicitTransitionId =
            context.TransitionId
            ?? (
                context.RecordFields != null
                && context.RecordFields.TryGetValue("transitionId", out var tid1)
                    ? tid1
                    : null
            )
            ?? (
                context.RecordFields != null
                && context.RecordFields.TryGetValue("transition_id", out var tid2)
                    ? tid2
                    : null
            );

        if (!string.IsNullOrWhiteSpace(explicitTransitionId))
        {
            var explicitMatch = workflow.Transitions.FirstOrDefault(t =>
                string.Equals(t.Id, explicitTransitionId.Trim(), StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    t.NameEn,
                    explicitTransitionId.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            );

            if (explicitMatch is not null)
            {
                var targetMatches =
                    IsWildcard(explicitMatch.ToStageKey)
                    || string.Equals(
                        explicitMatch.ToStageKey,
                        context.TargetStageKey,
                        StringComparison.OrdinalIgnoreCase
                    );
                var sourceMatches = explicitMatch.FromStageKeys.Any(f =>
                    IsWildcard(f)
                    || string.Equals(f, context.CurrentStageKey, StringComparison.OrdinalIgnoreCase)
                );

                if (targetMatches && sourceMatches)
                {
                    return EvaluateSingleTransition(
                        workflow,
                        fromStage,
                        toStage,
                        explicitMatch,
                        isBackward,
                        context
                    );
                }
            }
        }

        // Specific-Wins Precedence with Multi-Parallel Transition Preservation:
        // Tier 1: All Exact Direct transitions (CurrentStageKey -> TargetStageKey, neither is wildcard)
        var exactTransitions = workflow
            .Transitions.Where(t =>
                !IsWildcard(t.ToStageKey)
                && string.Equals(
                    t.ToStageKey,
                    context.TargetStageKey,
                    StringComparison.OrdinalIgnoreCase
                )
                && t.FromStageKeys.Any(f =>
                    !IsWildcard(f)
                    && string.Equals(f, context.CurrentStageKey, StringComparison.OrdinalIgnoreCase)
                )
            )
            .ToList();

        // Tier 2: All Outbound wildcard transitions (CurrentStageKey -> *)
        var outboundWildcardTransitions = workflow
            .Transitions.Where(t =>
                IsWildcard(t.ToStageKey)
                && t.FromStageKeys.Any(f =>
                    !IsWildcard(f)
                    && string.Equals(f, context.CurrentStageKey, StringComparison.OrdinalIgnoreCase)
                )
            )
            .ToList();

        // Tier 3: All Global Inbound wildcard transitions (* -> TargetStageKey)
        var inboundWildcardTransitions = workflow
            .Transitions.Where(t =>
                !IsWildcard(t.ToStageKey)
                && string.Equals(
                    t.ToStageKey,
                    context.TargetStageKey,
                    StringComparison.OrdinalIgnoreCase
                )
                && t.FromStageKeys.Any(IsWildcard)
            )
            .ToList();

        // Tier 4: All Global wildcard transitions (* -> *)
        var globalWildcardTransitions = workflow
            .Transitions.Where(t => IsWildcard(t.ToStageKey) && t.FromStageKeys.Any(IsWildcard))
            .ToList();

        // Tier 5: Synthesized inbound transition if target stage has allowInboundFromAny configured
        List<WorkflowTransitionSpec> candidates;
        if (exactTransitions.Count > 0)
        {
            candidates = exactTransitions;
        }
        else if (outboundWildcardTransitions.Count > 0)
        {
            candidates = outboundWildcardTransitions;
        }
        else if (inboundWildcardTransitions.Count > 0)
        {
            candidates = inboundWildcardTransitions;
        }
        else if (globalWildcardTransitions.Count > 0)
        {
            candidates = globalWildcardTransitions;
        }
        else if (toStage.IsInboundAllowedFromAny)
        {
            candidates = new List<WorkflowTransitionSpec>
            {
                new(
                    Id: $"synthetic-inbound-{toStage.StageKey}",
                    NameEn: $"Move to {toStage.LabelEn}",
                    NameAr: toStage.LabelAr,
                    FromStageKeys: new[] { "*" },
                    ToStageKey: toStage.StageKey,
                    DomainEventKey: "StageTransitioned",
                    AllowRollback: true
                ),
            };
        }
        else
        {
            candidates = new List<WorkflowTransitionSpec>();
        }

        if (candidates.Count == 0)
        {
            return Blocked(
                "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED",
                $"No transition is configured from '{context.CurrentStageKey}' to '{context.TargetStageKey}' in workflow '{workflow.NameEn}'.",
                null,
                toStage,
                isBackward
            );
        }

        if (candidates.Count == 1)
        {
            return EvaluateSingleTransition(
                workflow,
                fromStage,
                toStage,
                candidates[0],
                isBackward,
                context
            );
        }

        // Multiple parallel transitions exist at the highest precedence tier!
        // Evaluate candidates: if any is allowed, choose the eligible transition.
        WorkflowEvaluationResult? firstFailure = null;
        foreach (var candidate in candidates)
        {
            var res = EvaluateSingleTransition(
                workflow,
                fromStage,
                toStage,
                candidate,
                isBackward,
                context
            );
            if (res.IsAllowed)
            {
                return res;
            }
            firstFailure ??= res;
        }

        return firstFailure!;
    }

    /// <inheritdoc />
    public StageReplacementPlanResult PlanStageReplacement(
        WorkflowDefinitionSpec workflow,
        string stageKeyToRemove,
        string replacementStageKey,
        int activeRecordCount = 0
    )
    {
        if (workflow.Stages.Count <= 2)
        {
            return new StageReplacementPlanResult(
                false,
                "CRM_PIPELINE_MIN_TWO_STAGES",
                "A workflow must retain at least 2 active stages.",
                stageKeyToRemove,
                replacementStageKey,
                0,
                workflow.Stages
            );
        }

        if (
            string.Equals(stageKeyToRemove, replacementStageKey, StringComparison.OrdinalIgnoreCase)
        )
        {
            return new StageReplacementPlanResult(
                false,
                "CRM_STAGE_REPLACE_SAME_KEY",
                "Replacement stage must be different from the stage being removed.",
                stageKeyToRemove,
                replacementStageKey,
                0,
                workflow.Stages
            );
        }

        var target = workflow.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, stageKeyToRemove, StringComparison.OrdinalIgnoreCase)
        );
        var replacement = workflow.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, replacementStageKey, StringComparison.OrdinalIgnoreCase)
        );

        if (target is null || replacement is null)
        {
            return new StageReplacementPlanResult(
                false,
                "CRM_STAGE_NOT_FOUND",
                "Both the stage to remove and the replacement stage must exist in the workflow.",
                stageKeyToRemove,
                replacementStageKey,
                0,
                workflow.Stages
            );
        }

        var remaining = workflow
            .Stages.Where(s =>
                !string.Equals(s.StageKey, stageKeyToRemove, StringComparison.OrdinalIgnoreCase)
            )
            .OrderBy(s => s.SortOrder)
            .Select((s, idx) => s with { SortOrder = idx + 1 })
            .ToList();

        return new StageReplacementPlanResult(
            true,
            null,
            null,
            stageKeyToRemove,
            replacementStageKey,
            activeRecordCount,
            remaining
        );
    }
}
