using System.Globalization;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Represents UniversalWorkflowEngine in the CRM module.
/// </summary>
public sealed partial class UniversalWorkflowEngine
{
    private static bool EvaluateFieldCondition(string? actual, string op, string expected)
    {
        switch (op.ToLowerInvariant())
        {
            case "not_empty":
            case "is_not_empty":
                return !string.IsNullOrWhiteSpace(actual);
            case "not_equals":
            case "neq":
            case "!=":
                return !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
            case "greater_than":
            case "gt":
            case ">":
                return decimal.TryParse(
                        actual,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var aGt
                    )
                    && decimal.TryParse(
                        expected,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var eGt
                    )
                    && aGt > eGt;
            case "greater_or_equal":
            case "gte":
            case ">=":
                return decimal.TryParse(
                        actual,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var aGte
                    )
                    && decimal.TryParse(
                        expected,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var eGte
                    )
                    && aGte >= eGte;
            case "less_than":
            case "lt":
            case "<":
                return decimal.TryParse(
                        actual,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var aLt
                    )
                    && decimal.TryParse(
                        expected,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var eLt
                    )
                    && aLt < eLt;
            case "less_or_equal":
            case "lte":
            case "<=":
                return decimal.TryParse(
                        actual,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var aLte
                    )
                    && decimal.TryParse(
                        expected,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out var eLte
                    )
                    && aLte <= eLte;
            case "in":
                if (string.IsNullOrWhiteSpace(actual) || string.IsNullOrWhiteSpace(expected))
                {
                    return false;
                }
                var allowedSet = expected.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
                return allowedSet.Contains(actual.Trim(), StringComparer.OrdinalIgnoreCase);
            default:
                return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool IsWildcard(string? key) =>
        string.Equals(key, "*", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "any", StringComparison.OrdinalIgnoreCase);

    private static bool IsCategory(string? actual, string? ruleTypeKey, string expected)
    {
        if (string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return expected switch
        {
            "Restrict" => string.Equals(actual, "restrict", StringComparison.OrdinalIgnoreCase)
                || (
                    ruleTypeKey?.StartsWith("restrict.", StringComparison.OrdinalIgnoreCase)
                    ?? false
                ),
            "RequestInput" => string.Equals(actual, "input", StringComparison.OrdinalIgnoreCase)
                || (ruleTypeKey?.StartsWith("input.", StringComparison.OrdinalIgnoreCase) ?? false),
            "ValidateDetails" => string.Equals(
                actual,
                "validate",
                StringComparison.OrdinalIgnoreCase
            )
                || (
                    ruleTypeKey?.StartsWith("validate.", StringComparison.OrdinalIgnoreCase)
                    ?? false
                ),
            "PerformAction" => string.Equals(actual, "actions", StringComparison.OrdinalIgnoreCase)
                || string.Equals(actual, "action", StringComparison.OrdinalIgnoreCase)
                || (
                    ruleTypeKey?.StartsWith("action.", StringComparison.OrdinalIgnoreCase) ?? false
                ),
            _ => false,
        };
    }

    private static bool IsPromptedFieldPopulated(string field, WorkflowEvaluationContext context)
    {
        if (
            string.Equals(field, "canonicalContactId", StringComparison.OrdinalIgnoreCase)
            || string.Equals(field, "leadAccountOrContact", StringComparison.OrdinalIgnoreCase)
        )
        {
            return context.HasVerifiedContact || HasRecordFieldValue(context.RecordFields, field);
        }

        if (string.Equals(field, "estimatedAmount", StringComparison.OrdinalIgnoreCase))
        {
            return (context.EstimatedAmount.HasValue && context.EstimatedAmount.Value > 0m)
                || HasRecordFieldValue(context.RecordFields, field);
        }

        if (string.Equals(field, "targetCloseDate", StringComparison.OrdinalIgnoreCase))
        {
            return context.TargetCloseDate.HasValue
                || HasRecordFieldValue(context.RecordFields, field);
        }

        if (string.Equals(field, "primaryContactRole", StringComparison.OrdinalIgnoreCase))
        {
            return (context.BuyingCommitteeRoles is { Count: > 0 })
                || HasRecordFieldValue(context.RecordFields, field);
        }

        if (string.Equals(field, "lossReasonCode", StringComparison.OrdinalIgnoreCase))
        {
            return HasRecordFieldValue(context.RecordFields, field)
                || !string.IsNullOrWhiteSpace(context.Reason);
        }

        if (string.Equals(field, "closeNotes", StringComparison.OrdinalIgnoreCase))
        {
            return HasRecordFieldValue(context.RecordFields, field)
                || !string.IsNullOrWhiteSpace(context.Reason)
                || !string.IsNullOrWhiteSpace(context.AuditNote);
        }

        if (string.Equals(field, "disqualificationReasonCode", StringComparison.OrdinalIgnoreCase))
        {
            return HasRecordFieldValue(context.RecordFields, field)
                || !string.IsNullOrWhiteSpace(context.Reason);
        }

        if (string.Equals(field, "qualificationNotes", StringComparison.OrdinalIgnoreCase))
        {
            return HasRecordFieldValue(context.RecordFields, field)
                || !string.IsNullOrWhiteSpace(context.AuditNote)
                || !string.IsNullOrWhiteSpace(context.Reason);
        }

        if (string.Equals(field, "reason", StringComparison.OrdinalIgnoreCase))
        {
            return !string.IsNullOrWhiteSpace(context.Reason)
                || !string.IsNullOrWhiteSpace(context.AuditNote)
                || HasRecordFieldValue(context.RecordFields, field);
        }

        if (
            string.Equals(field, "stageTransitionNote", StringComparison.OrdinalIgnoreCase)
            || string.Equals(field, "auditNote", StringComparison.OrdinalIgnoreCase)
            || string.Equals(field, "comment", StringComparison.OrdinalIgnoreCase)
        )
        {
            return !string.IsNullOrWhiteSpace(context.AuditNote)
                || !string.IsNullOrWhiteSpace(context.Reason)
                || HasRecordFieldValue(context.RecordFields, field);
        }

        return HasRecordFieldValue(context.RecordFields, field);
    }

    private static bool HasRecordFieldValue(
        IReadOnlyDictionary<string, string?>? fields,
        string key
    )
    {
        if (fields is null || fields.Count == 0)
        {
            return false;
        }

        if (
            fields.TryGetValue(key, out var v1)
            && !string.IsNullOrWhiteSpace(v1)
            && !string.Equals(v1, "false", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        var bare = key.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
            ? key.Substring("custom:".Length)
            : $"custom:{key}";

        return fields.TryGetValue(bare, out var v2)
            && !string.IsNullOrWhiteSpace(v2)
            && !string.Equals(v2, "false", StringComparison.OrdinalIgnoreCase);
    }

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
        IEnumerable<string>? promptFields = null
    ) =>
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
            DomainEventToEmit: "GenericEvent"
        );
}
