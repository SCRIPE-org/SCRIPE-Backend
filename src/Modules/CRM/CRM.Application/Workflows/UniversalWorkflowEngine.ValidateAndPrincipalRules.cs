using System.Globalization;

namespace CRM.Application.Workflows;

public sealed partial class UniversalWorkflowEngine
{
    private static WorkflowEvaluationResult? EvaluateValidateRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        WorkflowTransitionSpec matched,
        WorkflowStageSpec toStage,
        bool isBackward,
        bool requiresReason,
        bool requiresAuditNote,
        HashSet<string> promptFields)
    {
        switch (rule.RuleTypeKey.ToLowerInvariant())
        {
            case "validate.verified_party":
                promptFields.Add("partyId");
                if (!context.HasVerifiedParty)
                {
                    return Blocked("CRM_OPPORTUNITY_PARTY_REQUIRED", "A verified Customer Account or Contact must be linked before executing this transition.", matched, toStage, isBackward, requiresReason, requiresAuditNote, promptFields);
                }
                break;

            case "validate.buying_committee_role":
                var requiredRolesCsv = GetParam(rule, "requiredRoles") ?? GetParam(rule, "requiredRole") ?? GetParam(rule, "role") ?? "DecisionMaker";
                promptFields.Add("primaryContactRole");
                var requiredRoles = requiredRolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var missingCommitteeRole = requiredRoles.FirstOrDefault(reqRole =>
                    context.BuyingCommitteeRoles is null || !context.BuyingCommitteeRoles.Contains(reqRole, StringComparer.OrdinalIgnoreCase));
                if (missingCommitteeRole is not null)
                {
                    return Blocked("CRM_BUYING_COMMITTEE_ROLE_REQUIRED", $"Buying Committee requires a linked Contact with stakeholder role '{missingCommitteeRole}'.", matched, toStage, isBackward, requiresReason, requiresAuditNote, promptFields);
                }
                break;

            case "validate.financial_forecast":
                promptFields.Add("estimatedAmount");
                promptFields.Add("targetCloseDate");
                var minThresholdStr = GetParam(rule, "minAmount") ?? "0";
                _ = decimal.TryParse(minThresholdStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var minThreshold);
                if (!context.EstimatedAmount.HasValue || context.EstimatedAmount.Value <= minThreshold)
                {
                    return Blocked("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Estimated Deal Amount must be greater than {minThreshold.ToString(CultureInfo.InvariantCulture)}.", matched, toStage, isBackward, requiresReason, requiresAuditNote, promptFields);
                }
                if (!context.TargetCloseDate.HasValue || context.TargetCloseDate.Value.Date < DateTime.UtcNow.Date)
                {
                    return Blocked("CRM_STAGE_EXIT_FIELD_REQUIRED", "A valid future Target Close Date is required.", matched, toStage, isBackward, requiresReason, requiresAuditNote, promptFields);
                }
                break;

            case "validate.active_quote":
                if (!context.HasActiveQuote)
                {
                    return Blocked("CRM_ACTIVE_QUOTE_REQUIRED", "An active CatalogPricing quotation must be attached before entering this stage.", matched, toStage, isBackward, requiresReason, requiresAuditNote, promptFields);
                }
                break;
        }

        return null;
    }

    private static bool EvaluateRolesAndPermissionsRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        out string requiredTokenDesc)
    {
        var principalsCsv = GetParam(rule, "principals") ?? GetParam(rule, "roles") ?? GetParam(rule, "role");
        var permissionsCsv = GetParam(rule, "permissions") ?? GetParam(rule, "permission");
        var quorum = GetParam(rule, "quorum") ?? "any";

        var tokens = new List<string>();
        if (!string.IsNullOrWhiteSpace(principalsCsv))
        {
            tokens.AddRange(principalsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }
        if (!string.IsNullOrWhiteSpace(permissionsCsv))
        {
            tokens.AddRange(permissionsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        requiredTokenDesc = string.Join(", ", tokens);
        if (tokens.Count == 0)
        {
            return true;
        }

        return string.Equals(quorum, "all", StringComparison.OrdinalIgnoreCase)
            ? tokens.All(t => IsPrincipalOrPermissionSatisfied(t, context))
            : tokens.Any(t => IsPrincipalOrPermissionSatisfied(t, context));
    }

    private static bool IsPrincipalOrPermissionSatisfied(string token, WorkflowEvaluationContext context)
    {
        if (string.Equals(token, "principal:record.owner", StringComparison.OrdinalIgnoreCase))
        {
            if (context.ActorUserId.HasValue && context.RecordOwnerUserId.HasValue && context.ActorUserId.Value == context.RecordOwnerUserId.Value)
            {
                return true;
            }
        }
        else if (string.Equals(token, "principal:record.creator", StringComparison.OrdinalIgnoreCase))
        {
            if (context.ActorUserId.HasValue && context.RecordCreatorUserId.HasValue && context.ActorUserId.Value == context.RecordCreatorUserId.Value)
            {
                return true;
            }
        }
        else if (string.Equals(token, "principal:record.owner_manager", StringComparison.OrdinalIgnoreCase))
        {
            if (context.ActorUserId.HasValue && context.OwnerManagerUserId.HasValue && context.ActorUserId.Value == context.OwnerManagerUserId.Value)
            {
                return true;
            }
        }
        else if (string.Equals(token, "principal:record.team_lead", StringComparison.OrdinalIgnoreCase))
        {
            if (context.ActorUserId.HasValue && context.TeamLeadUserId.HasValue && context.ActorUserId.Value == context.TeamLeadUserId.Value)
            {
                return true;
            }
        }
        else if (string.Equals(token, "principal:record.not_last_actor", StringComparison.OrdinalIgnoreCase))
        {
            return !context.ActorUserId.HasValue ||
                   !context.LastTransitionActorUserId.HasValue ||
                   context.ActorUserId.Value != context.LastTransitionActorUserId.Value;
        }

        if (context.UserPermissions != null && context.UserPermissions.Contains(token, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        if (context.UserRoles != null)
        {
            if (context.UserRoles.Contains(token, StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }

            var bareRole = token.StartsWith("pipe_role:", StringComparison.OrdinalIgnoreCase)
                ? token.Substring("pipe_role:".Length)
                : token.StartsWith("role:", StringComparison.OrdinalIgnoreCase)
                    ? token.Substring("role:".Length)
                    : token;
            if (context.UserRoles.Contains(bareRole, StringComparer.OrdinalIgnoreCase) ||
                context.UserRoles.Contains($"pipe_role:{bareRole}", StringComparer.OrdinalIgnoreCase) ||
                context.UserRoles.Contains($"role:{bareRole}", StringComparer.OrdinalIgnoreCase) ||
                context.UserRoles.Contains($"CRM_{bareRole.ToUpperInvariant()}", StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
