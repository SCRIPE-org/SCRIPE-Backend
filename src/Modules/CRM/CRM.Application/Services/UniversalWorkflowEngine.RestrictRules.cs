using System.Globalization;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Represents UniversalWorkflowEngine in the CRM module.
/// </summary>
public sealed partial class UniversalWorkflowEngine
{
    private static WorkflowEvaluationResult? EvaluateRestrictRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        WorkflowTransitionSpec matched,
        WorkflowStageSpec toStage,
        bool isBackward
    )
    {
        switch (rule.RuleTypeKey.ToLowerInvariant())
        {
            case "restrict.approval_required":
                if (!EvaluateApprovalRequired(rule, context))
                {
                    var reqApprovers = GetParam(rule, "principals")
                        ?? GetParam(rule, "approverRole")
                        ?? "role:sales_manager";
                    return Blocked(
                        "CRM_APPROVAL_REQUIRED",
                        $"Transition is blocked until approval is granted by '{reqApprovers}'.",
                        matched,
                        toStage,
                        isBackward
                    );
                }
                break;

            case "restrict.approval_matrix":
                var matrixError = EvaluateApprovalMatrixRule(
                    rule,
                    context,
                    matched,
                    toStage,
                    isBackward
                );
                if (matrixError is not null)
                {
                    return matrixError;
                }
                break;

            case "restrict.subtasks_completed":
                if (!context.AllActivitiesCompleted)
                {
                    return Blocked(
                        "CRM_ACTIVITIES_INCOMPLETE",
                        "All linked sales activities and follow-up tasks must be completed before moving to this stage.",
                        matched,
                        toStage,
                        isBackward
                    );
                }
                break;

            case "restrict.api_only":
                if (!context.IsSystemOrApiTrigger)
                {
                    return Blocked(
                        "CRM_TRANSITION_API_ONLY",
                        "This transition is restricted from manual user execution and can only be triggered by automated system events.",
                        matched,
                        toStage,
                        isBackward
                    );
                }
                break;

            case "restrict.separation_of_duties":
                if (
                    context.ActorUserId.HasValue
                    && context.LastTransitionActorUserId.HasValue
                    && context.ActorUserId.Value == context.LastTransitionActorUserId.Value
                )
                {
                    return Blocked(
                        "CRM_SEPARATION_OF_DUTIES",
                        "Four-Eyes compliance: the user who executed the previous status transition cannot approve or execute this transition.",
                        matched,
                        toStage,
                        isBackward
                    );
                }
                break;

            case "restrict.prior_status":
                var reqStagesCsv = GetParam(rule, "requiredStageKeys")
                    ?? GetParam(rule, "requiredStageKey");
                if (!string.IsNullOrWhiteSpace(reqStagesCsv))
                {
                    var reqStages = reqStagesCsv.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    );
                    var missingStage = reqStages.FirstOrDefault(reqStage =>
                        context.VisitedStageKeys is null
                        || !context.VisitedStageKeys.Contains(
                            reqStage,
                            StringComparer.OrdinalIgnoreCase
                        )
                    );
                    if (missingStage is not null)
                    {
                        return Blocked(
                            "CRM_PRIOR_STAGE_REQUIRED",
                            $"Record must have passed through stage '{missingStage}' before executing this transition.",
                            matched,
                            toStage,
                            isBackward
                        );
                    }
                }
                break;

            case "restrict.roles_permissions":
                if (!EvaluateRolesAndPermissionsRule(rule, context, out var requiredTokenDesc))
                {
                    return Blocked(
                        "CRM_STAGE_OVERRIDE_FORBIDDEN",
                        $"Transition requires role, principal, or permission '{requiredTokenDesc}'.",
                        matched,
                        toStage,
                        isBackward
                    );
                }
                break;

            case "restrict.field_value":
            case "restrict.multi_condition":
                return EvaluateFieldValueRule(rule, context, matched, toStage, isBackward);
        }

        return null;
    }

    private static bool EvaluateApprovalRequired(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context
    )
    {
        var principalsCsv = GetParam(rule, "principals")
            ?? GetParam(rule, "approverRole")
            ?? GetParam(rule, "roles");
        var quorum = GetParam(rule, "quorum") ?? "any";

        if (context.ApprovedByRoles is { Count: > 0 } && !string.IsNullOrWhiteSpace(principalsCsv))
        {
            var tokens = principalsCsv.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
            if (tokens.Length > 0)
            {
                return string.Equals(quorum, "all", StringComparison.OrdinalIgnoreCase)
                    ? tokens.All(t => IsApprovalTokenGranted(t, context))
                    : tokens.Any(t => IsApprovalTokenGranted(t, context));
            }
        }

        return context.HasManagerApproval;
    }

    private static WorkflowEvaluationResult? EvaluateApprovalMatrixRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        WorkflowTransitionSpec matched,
        WorkflowStageSpec toStage,
        bool isBackward
    )
    {
        var amount = context.EstimatedAmount ?? 0m;
        if (
            amount == 0m
            && context.RecordFields != null
            && context.RecordFields.TryGetValue("estimatedAmount", out var rawAmt)
        )
        {
            _ = decimal.TryParse(
                rawAmt,
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out amount
            );
        }

        var tier1MinStr = GetParam(rule, "tier1MinAmount") ?? "100000";
        var tier1Roles = GetParam(rule, "tier1Roles") ?? "role:sales_manager";
        var tier2MinStr = GetParam(rule, "tier2MinAmount") ?? "500000";
        var tier2Roles = GetParam(rule, "tier2Roles")
            ?? "role:commercial_director,role:finance_controller";
        var quorum = GetParam(rule, "quorum") ?? "all";

        _ = decimal.TryParse(
            tier1MinStr,
            NumberStyles.Any,
            CultureInfo.InvariantCulture,
            out var tier1Min
        );
        _ = decimal.TryParse(
            tier2MinStr,
            NumberStyles.Any,
            CultureInfo.InvariantCulture,
            out var tier2Min
        );

        string? matchedRolesCsv = null;
        string matchedQuorum = "any";

        if (tier2Min > 0m && amount >= tier2Min)
        {
            matchedRolesCsv = tier2Roles;
            matchedQuorum = quorum;
        }
        else if (tier1Min > 0m && amount >= tier1Min)
        {
            matchedRolesCsv = tier1Roles;
            matchedQuorum = "any";
        }

        if (string.IsNullOrWhiteSpace(matchedRolesCsv))
        {
            return null;
        }

        var requiredTokens = matchedRolesCsv.Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        bool approved;
        if (context.ApprovedByRoles is { Count: > 0 })
        {
            approved = string.Equals(matchedQuorum, "all", StringComparison.OrdinalIgnoreCase)
                ? requiredTokens.All(t => IsApprovalTokenGranted(t, context))
                : requiredTokens.Any(t => IsApprovalTokenGranted(t, context));
        }
        else
        {
            approved = context.HasManagerApproval;
        }

        if (!approved)
        {
            return Blocked(
                "CRM_APPROVAL_MATRIX_REQUIRED",
                $"Deal amount {amount.ToString(CultureInfo.InvariantCulture)} requires approval from '{matchedRolesCsv}' (Quorum: {matchedQuorum}).",
                matched,
                toStage,
                isBackward
            );
        }

        return null;
    }

    private static bool IsApprovalTokenGranted(string token, WorkflowEvaluationContext context)
    {
        if (context.ApprovedByRoles is null || context.ApprovedByRoles.Count == 0)
        {
            return false;
        }

        if (context.ApprovedByRoles.Contains(token, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        var bare =
            token.StartsWith("pipe_role:", StringComparison.OrdinalIgnoreCase)
                ? token.Substring("pipe_role:".Length)
            : token.StartsWith("role:", StringComparison.OrdinalIgnoreCase)
                ? token.Substring("role:".Length)
            : token;

        return context.ApprovedByRoles.Contains(bare, StringComparer.OrdinalIgnoreCase)
            || context.ApprovedByRoles.Contains($"role:{bare}", StringComparer.OrdinalIgnoreCase)
            || context.ApprovedByRoles.Contains(
                $"pipe_role:{bare}",
                StringComparer.OrdinalIgnoreCase
            );
    }
}
