using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Single transition evaluation and rule dispatch for <see cref="UniversalWorkflowEngine"/>.
/// </summary>
public sealed partial class UniversalWorkflowEngine
{
    private WorkflowEvaluationResult EvaluateSingleTransition(
        WorkflowDefinitionSpec workflow,
        WorkflowStageSpec? fromStage,
        WorkflowStageSpec toStage,
        WorkflowTransitionSpec matched,
        bool isBackward,
        WorkflowEvaluationContext context
    )
    {
        var isGlobalTransition =
            matched.FromStageKeys.Any(IsWildcard)
            || IsWildcard(matched.ToStageKey)
            || string.Equals(matched.Direction, "global", StringComparison.OrdinalIgnoreCase);
        var isTerminalTarget =
            string.Equals(toStage.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(toStage.StatusCategory, "done", StringComparison.OrdinalIgnoreCase);

        // Global wildcard transitions and terminal category transitions ("lost" / "done")
        // are not treated as locked rollbacks merely because a custom stage has a higher SortOrder.
        if (isBackward && !isGlobalTransition && !isTerminalTarget && !matched.AllowRollback)
        {
            return Blocked(
                "CRM_WORKFLOW_TRANSITION_LOCKED",
                $"Transition '{matched.NameEn}' is locked in workflow '{workflow.NameEn}'.",
                matched,
                toStage,
                isBackward
            );
        }

        var promptFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var isLostTransition = string.Equals(
            toStage.StatusCategory,
            "lost",
            StringComparison.OrdinalIgnoreCase
        );
        // Exiting fields are only prompted/required when moving forward to an active stage (not on backward rollback or lost transitions)
        if (!isBackward && !isLostTransition && fromStage?.RequiredExitFields is { Count: > 0 })
        {
            foreach (var f in fromStage.RequiredExitFields)
            {
                promptFields.Add(f);
            }
        }

        var requiresReason = false;
        var requiresAuditNote = false;
        var triggersConversion = !isBackward && toStage.TriggersDealConversion;
        var postActions = new List<string>();
        var domainEvent = string.IsNullOrWhiteSpace(matched.DomainEventKey)
            ? "GenericEvent"
            : matched.DomainEventKey;

        var rules = matched.Rules ?? Array.Empty<WorkflowRuleSpec>();

        foreach (var rule in rules.Where(r => IsCategory(r.Category, r.RuleTypeKey, "Restrict")))
        {
            var restrictError = EvaluateRestrictRule(rule, context, matched, toStage, isBackward);
            if (restrictError is not null)
            {
                return restrictError;
            }
        }

        var promptedInputFields = new List<string>();
        foreach (
            var rule in rules.Where(r => IsCategory(r.Category, r.RuleTypeKey, "RequestInput"))
        )
        {
            if (
                string.Equals(
                    rule.RuleTypeKey,
                    "input.prompt_fields",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                var fieldsCsv = GetParam(rule, "fields");
                if (!string.IsNullOrWhiteSpace(fieldsCsv))
                {
                    foreach (
                        var field in fieldsCsv.Split(
                            ',',
                            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                        )
                    )
                    {
                        promptFields.Add(field);
                        promptedInputFields.Add(field);
                    }
                }
            }
            else if (
                string.Equals(
                    rule.RuleTypeKey,
                    "input.require_reason_and_note",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                requiresReason = true;
                requiresAuditNote = true;
            }
        }

        if (context.ValidateInputProvided)
        {
            if (
                requiresReason
                && (string.IsNullOrWhiteSpace(context.Reason) || context.Reason.Trim().Length < 5)
            )
            {
                return Blocked(
                    "CRM_OVERRIDE_REASON_REQUIRED",
                    "A structured transition reason of at least 5 characters is required.",
                    matched,
                    toStage,
                    isBackward,
                    requiresReason,
                    requiresAuditNote,
                    promptFields
                );
            }

            if (
                requiresAuditNote
                && (
                    string.IsNullOrWhiteSpace(context.AuditNote)
                    && (
                        string.IsNullOrWhiteSpace(context.Reason)
                        || context.Reason.Trim().Length < 5
                    )
                )
            )
            {
                return Blocked(
                    "CRM_AUDIT_NOTE_REQUIRED",
                    "An executive audit note of at least 5 characters is required for this transition.",
                    matched,
                    toStage,
                    isBackward,
                    requiresReason,
                    requiresAuditNote,
                    promptFields
                );
            }
        }

        foreach (
            var rule in rules.Where(r => IsCategory(r.Category, r.RuleTypeKey, "ValidateDetails"))
        )
        {
            var valError = EvaluateValidateRule(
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
            if (valError is not null)
            {
                return valError;
            }
        }

        if (context.ValidateInputProvided && context.RecordFields is not null)
        {
            foreach (var reqField in promptedInputFields)
            {
                if (!IsPromptedFieldPopulated(reqField, context))
                {
                    return Blocked(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Required transition input field '{reqField}' must be populated.",
                        matched,
                        toStage,
                        isBackward,
                        requiresReason,
                        requiresAuditNote,
                        promptFields
                    );
                }
            }
        }

        foreach (
            var rule in rules.Where(r => IsCategory(r.Category, r.RuleTypeKey, "PerformAction"))
        )
        {
            postActions.Add(rule.RuleTypeKey);
            if (
                string.Equals(
                    rule.RuleTypeKey,
                    "action.convert_lead_to_deal",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                triggersConversion = true;
            }
            else if (
                string.Equals(
                    rule.RuleTypeKey,
                    "action.emit_event_webhook",
                    StringComparison.OrdinalIgnoreCase
                )
            )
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
            DomainEventToEmit: domainEvent
        );
    }
}
