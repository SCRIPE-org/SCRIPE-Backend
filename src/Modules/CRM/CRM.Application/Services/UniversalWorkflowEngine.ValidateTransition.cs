using System.Globalization;
using System.Text.Json;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Validation rule and field condition evaluators for <see cref="UniversalWorkflowEngine"/>.
/// </summary>
public sealed partial class UniversalWorkflowEngine
{
    private static WorkflowEvaluationResult? EvaluateValidateRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        WorkflowStageSpec? fromStage,
        WorkflowTransitionSpec matched,
        WorkflowStageSpec toStage,
        bool isBackward,
        bool requiresReason,
        bool requiresAuditNote,
        HashSet<string> promptFields
    )
    {
        switch (rule.RuleTypeKey.ToLowerInvariant())
        {
            case "validate.verified_party":
                promptFields.Add("partyId");
                if (!context.HasVerifiedParty)
                {
                    return Blocked(
                        "CRM_OPPORTUNITY_PARTY_REQUIRED",
                        "A verified Customer Account or Contact must be linked before executing this transition.",
                        matched,
                        toStage,
                        isBackward,
                        requiresReason,
                        requiresAuditNote,
                        promptFields
                    );
                }
                break;

            case "validate.buying_committee_role":
                var requiredRolesCsv =
                    GetParam(rule, "requiredRoles")
                    ?? GetParam(rule, "requiredRole")
                    ?? GetParam(rule, "role")
                    ?? "DecisionMaker";
                promptFields.Add("primaryContactRole");
                var requiredRoles = requiredRolesCsv.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
                var missingCommitteeRole = requiredRoles.FirstOrDefault(reqRole =>
                    context.BuyingCommitteeRoles is null
                    || !context.BuyingCommitteeRoles.Contains(
                        reqRole,
                        StringComparer.OrdinalIgnoreCase
                    )
                );
                if (missingCommitteeRole is not null)
                {
                    return Blocked(
                        "CRM_BUYING_COMMITTEE_ROLE_REQUIRED",
                        $"Buying Committee requires a linked Contact with stakeholder role '{missingCommitteeRole}'.",
                        matched,
                        toStage,
                        isBackward,
                        requiresReason,
                        requiresAuditNote,
                        promptFields
                    );
                }
                break;

            case "validate.financial_forecast":
                var checkAmount = !string.Equals(
                    GetParam(rule, "requireEstimatedAmount"),
                    "false",
                    StringComparison.OrdinalIgnoreCase
                );
                var checkCloseDate = !string.Equals(
                    GetParam(rule, "requireTargetCloseDate"),
                    "false",
                    StringComparison.OrdinalIgnoreCase
                );
                if (checkAmount)
                {
                    promptFields.Add("estimatedAmount");
                    var minThresholdStr = GetParam(rule, "minAmount") ?? "0";
                    _ = decimal.TryParse(
                        minThresholdStr,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var minThreshold
                    );
                    if (
                        !context.EstimatedAmount.HasValue
                        || (
                            minThreshold > 0m
                                ? context.EstimatedAmount.Value < minThreshold
                                : context.EstimatedAmount.Value <= 0m
                        )
                    )
                    {
                        return Blocked(
                            "CRM_STAGE_EXIT_FIELD_REQUIRED",
                            $"Estimated Deal Amount must be greater than {minThreshold.ToString(CultureInfo.InvariantCulture)}.",
                            matched,
                            toStage,
                            isBackward,
                            requiresReason,
                            requiresAuditNote,
                            promptFields
                        );
                    }
                }
                if (checkCloseDate)
                {
                    promptFields.Add("targetCloseDate");
                    if (
                        !context.TargetCloseDate.HasValue
                        || context.TargetCloseDate.Value.Date < DateTime.UtcNow.Date
                    )
                    {
                        return Blocked(
                            "CRM_STAGE_EXIT_FIELD_REQUIRED",
                            "A valid future Target Close Date is required.",
                            matched,
                            toStage,
                            isBackward,
                            requiresReason,
                            requiresAuditNote,
                            promptFields
                        );
                    }
                }
                break;

            case "validate.active_quote":
                if (!context.HasActiveQuote)
                {
                    return Blocked(
                        "CRM_ACTIVE_QUOTE_REQUIRED",
                        "An active CatalogPricing quotation must be attached before entering this stage.",
                        matched,
                        toStage,
                        isBackward,
                        requiresReason,
                        requiresAuditNote,
                        promptFields
                    );
                }
                break;

            case "validate.multi_condition":
            case "validate.field_value":
                return EvaluateFieldValueRule(
                    rule,
                    context,
                    matched,
                    toStage,
                    isBackward,
                    requiresReason,
                    requiresAuditNote,
                    promptFields
                );

            case "validate.stage_playbook_completed":
                return EvaluateStagePlaybookCompletedRule(
                    rule,
                    context,
                    fromStage,
                    matched,
                    toStage,
                    isBackward,
                    requiresReason,
                    requiresAuditNote,
                    promptFields
                );
        }

        return null;
    }
}
