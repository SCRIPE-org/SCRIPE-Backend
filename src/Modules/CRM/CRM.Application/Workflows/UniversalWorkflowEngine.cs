using System.Globalization;

namespace CRM.Application.Workflows;

/// <summary>
/// Deterministic implementation of <see cref="IWorkflowEngine"/> supporting 2..N stages,
/// multi-source transitions, Safe Status Replacement, and the 4-Category Rule Catalog (`SCRIPE-751` / `SCRIPE-767`).
/// </summary>
public sealed class UniversalWorkflowEngine : IWorkflowEngine
{
    /// <inheritdoc />
    public WorkflowEvaluationResult EvaluateTransition(
        WorkflowDefinitionSpec workflow,
        WorkflowEvaluationContext context)
    {
        var fromStage = workflow.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, context.CurrentStageKey, StringComparison.OrdinalIgnoreCase));
        var toStage = workflow.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, context.TargetStageKey, StringComparison.OrdinalIgnoreCase));

        if (toStage is null)
        {
            return Blocked(
                "CRM_WORKFLOW_TARGET_NOT_FOUND",
                $"Target stage '{context.TargetStageKey}' does not exist in workflow '{workflow.NameEn}'.",
                null,
                null,
                false);
        }

        var isBackward = fromStage is not null && toStage.SortOrder < fromStage.SortOrder;

        // 1. Match transition: exact FromStageKeys match takes precedence over wildcard '*'
        var exactTransition = workflow.Transitions.FirstOrDefault(t =>
            string.Equals(t.ToStageKey, context.TargetStageKey, StringComparison.OrdinalIgnoreCase) &&
            t.FromStageKeys.Any(f =>
                !IsWildcard(f) &&
                string.Equals(f, context.CurrentStageKey, StringComparison.OrdinalIgnoreCase)));

        var wildcardTransition = workflow.Transitions.FirstOrDefault(t =>
            (string.Equals(t.ToStageKey, context.TargetStageKey, StringComparison.OrdinalIgnoreCase) || IsWildcard(t.ToStageKey)) &&
            t.FromStageKeys.Any(IsWildcard));

        var matched = exactTransition ?? wildcardTransition;
        if (matched is null)
        {
            return Blocked(
                "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED",
                $"No transition is configured from '{context.CurrentStageKey}' to '{context.TargetStageKey}' in workflow '{workflow.NameEn}'.",
                null,
                toStage,
                isBackward);
        }

        if (!matched.AllowRollback)
        {
            return Blocked(
                "CRM_WORKFLOW_TRANSITION_LOCKED",
                $"Transition '{matched.NameEn}' is locked in workflow '{workflow.NameEn}'.",
                matched,
                toStage,
                isBackward);
        }

        var promptFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (fromStage?.RequiredExitFields is { Count: > 0 })
        {
            foreach (var f in fromStage.RequiredExitFields)
            {
                promptFields.Add(f);
            }
        }

        var requiresReason = isBackward;
        var requiresAuditNote = false;
        var triggersConversion = !isBackward && toStage.TriggersDealConversion;
        var postActions = new List<string>();
        var domainEvent = string.IsNullOrWhiteSpace(matched.DomainEventKey) ? "GenericEvent" : matched.DomainEventKey;

        var rules = matched.Rules ?? Array.Empty<WorkflowRuleSpec>();

        // 2. Evaluate Category 1: Restrict (Conditions)
        foreach (var rule in rules.Where(r => IsCategory(r.Category, "Restrict")))
        {
            var restrictError = EvaluateRestrictRule(rule, context, matched, toStage, isBackward);
            if (restrictError is not null)
            {
                return restrictError;
            }
        }

        // 3. Evaluate Category 2: RequestInput (Dynamic Transition Screen)
        foreach (var rule in rules.Where(r => IsCategory(r.Category, "RequestInput")))
        {
            if (string.Equals(rule.RuleTypeKey, "input.prompt_fields", StringComparison.OrdinalIgnoreCase))
            {
                var fieldsCsv = GetParam(rule, "fields");
                if (!string.IsNullOrWhiteSpace(fieldsCsv))
                {
                    foreach (var field in fieldsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        promptFields.Add(field);
                    }
                }
            }
            else if (string.Equals(rule.RuleTypeKey, "input.require_reason_and_note", StringComparison.OrdinalIgnoreCase))
            {
                requiresReason = true;
                requiresAuditNote = true;
            }
        }

        if (context.ValidateInputProvided)
        {
            if (requiresReason && (string.IsNullOrWhiteSpace(context.Reason) || context.Reason.Trim().Length < 5))
            {
                return Blocked(
                    "CRM_OVERRIDE_REASON_REQUIRED",
                    "A structured transition reason of at least 5 characters is required.",
                    matched,
                    toStage,
                    isBackward,
                    requiresReason,
                    requiresAuditNote,
                    promptFields);
            }

            if (requiresAuditNote && (string.IsNullOrWhiteSpace(context.AuditNote) && (string.IsNullOrWhiteSpace(context.Reason) || context.Reason.Trim().Length < 5)))
            {
                return Blocked(
                    "CRM_AUDIT_NOTE_REQUIRED",
                    "An executive audit note of at least 5 characters is required for this transition.",
                    matched,
                    toStage,
                    isBackward,
                    requiresReason,
                    requiresAuditNote,
                    promptFields);
            }
        }

        // 4. Evaluate Category 3: ValidateDetails (Pre-Commit Validators)
        foreach (var rule in rules.Where(r => IsCategory(r.Category, "ValidateDetails")))
        {
            var valError = EvaluateValidateRule(rule, context, matched, toStage, isBackward, requiresReason, requiresAuditNote, promptFields);
            if (valError is not null)
            {
                return valError;
            }
        }

        // 5. Evaluate Category 4: PerformAction (Post-Functions)
        foreach (var rule in rules.Where(r => IsCategory(r.Category, "PerformAction")))
        {
            postActions.Add(rule.RuleTypeKey);
            if (string.Equals(rule.RuleTypeKey, "action.convert_lead_to_deal", StringComparison.OrdinalIgnoreCase))
            {
                triggersConversion = true;
            }
            else if (string.Equals(rule.RuleTypeKey, "action.emit_event_webhook", StringComparison.OrdinalIgnoreCase))
            {
                var ev = GetParam(rule, "eventKey");
                if (!string.IsNullOrWhiteSpace(ev))
                {
                    domainEvent = ev;
                }
            }
        }

        return new WorkflowEvaluationResult(
            IsAllowed: true,
            ErrorCode: null,
            ErrorMessage: null,
            MatchedTransition: matched,
            TargetStage: toStage,
            IsBackward: isBackward,
            TriggersDealConversion: triggersConversion,
            RequiresReason: requiresReason,
            RequiresAuditNote: requiresAuditNote,
            RequiredPromptFields: promptFields.ToList(),
            PostActionsToExecute: postActions,
            DomainEventToEmit: domainEvent);
    }

    /// <inheritdoc />
    public StageReplacementPlanResult PlanStageReplacement(
        WorkflowDefinitionSpec workflow,
        string stageKeyToRemove,
        string replacementStageKey,
        int activeRecordCount = 0)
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
                workflow.Stages);
        }

        if (string.Equals(stageKeyToRemove, replacementStageKey, StringComparison.OrdinalIgnoreCase))
        {
            return new StageReplacementPlanResult(
                false,
                "CRM_STAGE_REPLACE_SAME_KEY",
                "Replacement stage must be different from the stage being removed.",
                stageKeyToRemove,
                replacementStageKey,
                0,
                workflow.Stages);
        }

        var target = workflow.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, stageKeyToRemove, StringComparison.OrdinalIgnoreCase));
        var replacement = workflow.Stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, replacementStageKey, StringComparison.OrdinalIgnoreCase));

        if (target is null || replacement is null)
        {
            return new StageReplacementPlanResult(
                false,
                "CRM_STAGE_NOT_FOUND",
                "Both the stage to remove and the replacement stage must exist in the workflow.",
                stageKeyToRemove,
                replacementStageKey,
                0,
                workflow.Stages);
        }

        var remaining = workflow.Stages
            .Where(s => !string.Equals(s.StageKey, stageKeyToRemove, StringComparison.OrdinalIgnoreCase))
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
            remaining);
    }

    private static WorkflowEvaluationResult? EvaluateRestrictRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        WorkflowTransitionSpec matched,
        WorkflowStageSpec toStage,
        bool isBackward)
    {
        switch (rule.RuleTypeKey.ToLowerInvariant())
        {
            case "restrict.approval_required":
                if (!context.HasManagerApproval)
                {
                    return Blocked("CRM_APPROVAL_REQUIRED", "Transition is blocked until Manager / Commercial Director approval is granted.", matched, toStage, isBackward);
                }
                break;

            case "restrict.subtasks_completed":
                if (!context.AllActivitiesCompleted)
                {
                    return Blocked("CRM_ACTIVITIES_INCOMPLETE", "All linked sales activities and follow-up tasks must be completed before moving to this stage.", matched, toStage, isBackward);
                }
                break;

            case "restrict.api_only":
                if (!context.IsSystemOrApiTrigger)
                {
                    return Blocked("CRM_TRANSITION_API_ONLY", "This transition is restricted from manual user execution and can only be triggered by automated system events.", matched, toStage, isBackward);
                }
                break;

            case "restrict.separation_of_duties":
                if (context.ActorUserId.HasValue &&
                    context.LastTransitionActorUserId.HasValue &&
                    context.ActorUserId.Value == context.LastTransitionActorUserId.Value)
                {
                    return Blocked("CRM_SEPARATION_OF_DUTIES", "Four-Eyes compliance: the user who executed the previous status transition cannot approve or execute this transition.", matched, toStage, isBackward);
                }
                break;

            case "restrict.prior_status":
                var reqStage = GetParam(rule, "requiredStageKey");
                if (!string.IsNullOrWhiteSpace(reqStage) &&
                    (context.VisitedStageKeys is null || !context.VisitedStageKeys.Contains(reqStage, StringComparer.OrdinalIgnoreCase)))
                {
                    return Blocked("CRM_PRIOR_STAGE_REQUIRED", $"Record must have passed through stage '{reqStage}' before executing this transition.", matched, toStage, isBackward);
                }
                break;

            case "restrict.roles_permissions":
                var reqPerm = GetParam(rule, "permission") ?? GetParam(rule, "role");
                if (!string.IsNullOrWhiteSpace(reqPerm))
                {
                    var hasPerm = (context.UserPermissions != null && context.UserPermissions.Contains(reqPerm, StringComparer.OrdinalIgnoreCase)) ||
                                  (context.UserRoles != null && context.UserRoles.Contains(reqPerm, StringComparer.OrdinalIgnoreCase));
                    if (!hasPerm)
                    {
                        return Blocked("CRM_STAGE_OVERRIDE_FORBIDDEN", $"Transition requires role or permission '{reqPerm}'.", matched, toStage, isBackward);
                    }
                }
                break;

            case "restrict.field_value":
                var fieldKey = GetParam(rule, "fieldKey");
                var op = GetParam(rule, "operator") ?? "equals";
                var expected = GetParam(rule, "value");
                if (!string.IsNullOrWhiteSpace(fieldKey) && expected is not null)
                {
                    string? actual = null;
                    context.RecordFields?.TryGetValue(fieldKey, out actual);
                    if (!EvaluateFieldCondition(actual, op, expected))
                    {
                        return Blocked("CRM_FIELD_CONDITION_FAILED", $"Field '{fieldKey}' does not satisfy condition '{op} {expected}'.", matched, toStage, isBackward);
                    }
                }
                break;
        }

        return null;
    }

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
                var requiredRole = GetParam(rule, "role") ?? "DecisionMaker";
                promptFields.Add("primaryContactRole");
                if (context.BuyingCommitteeRoles is null || !context.BuyingCommitteeRoles.Contains(requiredRole, StringComparer.OrdinalIgnoreCase))
                {
                    return Blocked("CRM_BUYING_COMMITTEE_ROLE_REQUIRED", $"Buying Committee requires a linked Contact with stakeholder role '{requiredRole}'.", matched, toStage, isBackward, requiresReason, requiresAuditNote, promptFields);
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

    private static bool EvaluateFieldCondition(string? actual, string op, string expected)
    {
        switch (op.ToLowerInvariant())
        {
            case "not_equals":
                return !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
            case "greater_than":
                return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out var aGt) &&
                       decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out var eGt) &&
                       aGt > eGt;
            case "less_than":
                return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out var aLt) &&
                       decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out var eLt) &&
                       aLt < eLt;
            default:
                return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool IsWildcard(string? key) =>
        string.Equals(key, "*", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(key, "any", StringComparison.OrdinalIgnoreCase);

    private static bool IsCategory(string? actual, string expected) =>
        string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

    private static string? GetParam(WorkflowRuleSpec rule, string key) =>
        rule.Parameters != null && rule.Parameters.TryGetValue(key, out var val) ? val : null;

    private static WorkflowEvaluationResult Blocked(
        string code,
        string message,
        WorkflowTransitionSpec? transition,
        WorkflowStageSpec? targetStage,
        bool isBackward,
        bool requiresReason = false,
        bool requiresAuditNote = false,
        IEnumerable<string>? promptFields = null) =>
        new(
            IsAllowed: false,
            ErrorCode: code,
            ErrorMessage: message,
            MatchedTransition: transition,
            TargetStage: targetStage,
            IsBackward: isBackward,
            TriggersDealConversion: false,
            RequiresReason: requiresReason,
            RequiresAuditNote: requiresAuditNote,
            RequiredPromptFields: promptFields?.ToList() ?? new List<string>(),
            PostActionsToExecute: Array.Empty<string>(),
            DomainEventToEmit: "GenericEvent");
}
