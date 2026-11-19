using Core.Application.Common;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Stage transition workflow evaluation and authorization helpers for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private async Task<(
        Error? Error,
        OpportunityStageTransitionKind Kind,
        bool UsedOverride,
        WorkflowEvaluationResult? EvalResult
    )> EvaluateStageTransitionAuthorizationAsync(
        CrmOpportunity opportunity,
        CrmPipeline pipeline,
        List<CrmPipelineStage> stages,
        CrmPipelineStage? currentStage,
        CrmPipelineStage targetStage,
        string fromStageKey,
        string? userProvidedReason,
        string effectiveReason,
        string? transitionId,
        CancellationToken ct
    )
    {
        var idxCurrent = currentStage != null ? stages.IndexOf(currentStage) : 0;
        var idxTarget = stages.IndexOf(targetStage);
        var isAdjacentForward = idxTarget == idxCurrent + 1;

        if (CRM.Application.Mapping.WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
        {
            var spec = CRM.Application.Mapping.WorkflowPipelineMapper.BuildSpec(
                pipeline,
                stages,
                out var referencedPerms
            );
            var grantedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var perm in referencedPerms)
            {
                if (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission(perm))
                {
                    grantedPerms.Add(perm);
                }
            }

            var evalContext = await BuildOpportunityEvaluationContextAsync(
                opportunity,
                targetStage,
                fromStageKey,
                userProvidedReason,
                transitionId,
                grantedPerms,
                ct
            );

            var evalResult = _workflowEngine.EvaluateTransition(spec, evalContext);
            if (!evalResult.IsAllowed)
            {
                if (
                    string.Equals(
                        evalResult.ErrorCode,
                        "CRM_WORKFLOW_TRANSITION_LOCKED",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    if (
                        _currentUser.IsSystemProtectedAdmin
                        || _currentUser.HasPermission("crm.opportunities.stage.override")
                    )
                    {
                        if (
                            string.IsNullOrWhiteSpace(userProvidedReason)
                            || userProvidedReason.Length < 5
                        )
                        {
                            return (
                                Error.Validation(
                                    "CRM_OVERRIDE_REASON_REQUIRED",
                                    "An audited reason of at least 5 characters is required for locked workflow transitions."
                                ),
                                default,
                                false,
                                evalResult
                            );
                        }

                        var lockedOverrideKind =
                            idxTarget > idxCurrent
                                ? OpportunityStageTransitionKind.OverrideSkipForward
                                : OpportunityStageTransitionKind.OverrideBackward;
                        return (null, lockedOverrideKind, true, evalResult);
                    }

                    return (
                        Error.Forbidden(
                            "CRM_WORKFLOW_TRANSITION_LOCKED",
                            evalResult.ErrorMessage
                                ?? "This workflow transition is locked and requires override authorization."
                        ),
                        default,
                        false,
                        evalResult
                    );
                }

                var code = evalResult.ErrorCode ?? "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED";
                var msg = evalResult.ErrorMessage ?? "Workflow transition is not allowed.";

                if (
                    string.Equals(
                        targetStage.StatusCategory,
                        "lost",
                        StringComparison.OrdinalIgnoreCase
                    )
                    && (
                        string.Equals(
                            code,
                            "CRM_STAGE_EXIT_FIELD_REQUIRED",
                            StringComparison.OrdinalIgnoreCase
                        )
                        || string.Equals(
                            code,
                            "CRM_STAGE_LOSS_REASON_REQUIRED",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    && (
                        msg.Contains("lossReasonCode", StringComparison.OrdinalIgnoreCase)
                        || string.IsNullOrWhiteSpace(opportunity.LossReasonCode)
                    )
                )
                {
                    return (
                        Error.Validation(
                            "CRM_STAGE_LOSS_REASON_REQUIRED",
                            "A valid loss reason code is required when closing an opportunity as Lost."
                        ),
                        default,
                        false,
                        evalResult
                    );
                }

                if (
                    code
                    is "CRM_STAGE_OVERRIDE_FORBIDDEN"
                        or "CRM_TRANSITION_API_ONLY"
                        or "CRM_SEPARATION_OF_DUTIES"
                )
                {
                    return (Error.Forbidden(code, msg), default, false, evalResult);
                }

                return (Error.Validation(code, msg), default, false, evalResult);
            }

            var configuredKind =
                isAdjacentForward ? OpportunityStageTransitionKind.AdjacentForward
                : idxTarget > idxCurrent ? OpportunityStageTransitionKind.OverrideSkipForward
                : OpportunityStageTransitionKind.OverrideBackward;

            return (null, configuredKind, !isAdjacentForward, evalResult);
        }

        if (isAdjacentForward)
        {
            return (null, OpportunityStageTransitionKind.AdjacentForward, false, null);
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.opportunities.stage.override")
        )
        {
            return (
                Error.Forbidden(
                    "CRM_STAGE_OVERRIDE_FORBIDDEN",
                    "Skipping or moving stages backward requires the 'crm.opportunities.stage.override' permission."
                ),
                default,
                false,
                null
            );
        }

        if (string.IsNullOrWhiteSpace(effectiveReason) || effectiveReason.Length < 5)
        {
            return (
                Error.Validation(
                    "CRM_OVERRIDE_REASON_REQUIRED",
                    "An audited reason of at least 5 characters is required for stage overrides."
                ),
                default,
                false,
                null
            );
        }

        var overrideKind =
            idxTarget > idxCurrent
                ? OpportunityStageTransitionKind.OverrideSkipForward
                : OpportunityStageTransitionKind.OverrideBackward;

        return (null, overrideKind, true, null);
    }
}
