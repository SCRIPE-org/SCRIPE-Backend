using System.Globalization;
using System.Text.Json;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Field value condition evaluation for <see cref="UniversalWorkflowEngine"/>.
/// </summary>
public sealed partial class UniversalWorkflowEngine
{
    private static WorkflowEvaluationResult? EvaluateFieldValueRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        WorkflowTransitionSpec matched,
        WorkflowStageSpec toStage,
        bool isBackward,
        bool requiresReason = false,
        bool requiresAuditNote = false,
        HashSet<string>? promptFields = null
    )
    {
        var conditionsJson = GetParam(rule, "conditionsJson");
        var join = GetParam(rule, "conditionJoin") ?? "AND";

        if (!string.IsNullOrWhiteSpace(conditionsJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(conditionsJson);
                if (
                    doc.RootElement.ValueKind == JsonValueKind.Array
                    && doc.RootElement.GetArrayLength() > 0
                )
                {
                    var results =
                        new List<(bool Passed, string Field, string Op, string Expected)>();
                    foreach (var cond in doc.RootElement.EnumerateArray())
                    {
                        var fk = (
                            cond.TryGetProperty("fieldKey", out var fkProp)
                            && fkProp.ValueKind == JsonValueKind.String
                                ? fkProp.GetString()
                            : cond.TryGetProperty("field", out var fProp)
                            && fProp.ValueKind == JsonValueKind.String
                                ? fProp.GetString()
                            : null
                        )?.Trim();
                        if (string.IsNullOrWhiteSpace(fk))
                        {
                            continue;
                        }

                        var cOp =
                            (
                                cond.TryGetProperty("operator", out var opProp)
                                && opProp.ValueKind == JsonValueKind.String
                                    ? opProp.GetString()
                                    : "equals"
                            ) ?? "equals";
                        var cExp =
                            (
                                cond.TryGetProperty("value", out var vProp)
                                    ? (
                                        vProp.ValueKind == JsonValueKind.String
                                            ? vProp.GetString()
                                            : vProp.GetRawText()
                                    )
                                    : string.Empty
                            ) ?? string.Empty;

                        var actual = ResolveActualFieldValue(fk, context);
                        results.Add((EvaluateFieldCondition(actual, cOp, cExp), fk, cOp, cExp));
                    }

                    if (results.Count > 0)
                    {
                        if (string.Equals(join, "OR", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!results.Any(r => r.Passed))
                            {
                                var firstFailed = results[0];
                                return Blocked(
                                    "CRM_FIELD_CONDITION_FAILED",
                                    $"None of the OR field conditions were satisfied (first: '{firstFailed.Field}' {firstFailed.Op} '{firstFailed.Expected}').",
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

                        var failed = results.FirstOrDefault(r => !r.Passed);
                        if (failed.Field is not null)
                        {
                            return Blocked(
                                "CRM_FIELD_CONDITION_FAILED",
                                $"Field '{failed.Field}' does not satisfy condition '{failed.Op} {failed.Expected}'.",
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
            }
            catch (JsonException)
            {
                // Fall back to single field condition below
            }
        }

        var fieldKey = GetParam(rule, "fieldKey");
        var op = GetParam(rule, "operator") ?? "equals";
        var expected = GetParam(rule, "value") ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(fieldKey))
        {
            var actual = ResolveActualFieldValue(fieldKey, context);
            if (!EvaluateFieldCondition(actual, op, expected))
            {
                return Blocked(
                    "CRM_FIELD_CONDITION_FAILED",
                    $"Field '{fieldKey}' does not satisfy condition '{op} {expected}'.",
                    matched,
                    toStage,
                    isBackward,
                    requiresReason,
                    requiresAuditNote,
                    promptFields
                );
            }
        }

        return null;
    }

    private static string? ResolveActualFieldValue(
        string fieldKey,
        WorkflowEvaluationContext context
    )
    {
        string? actual = null;
        context.RecordFields?.TryGetValue(fieldKey, out actual);
        if (actual is null && context.RecordFields != null)
        {
            var altKey = fieldKey.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
                ? fieldKey.Substring("custom:".Length)
                : $"custom:{fieldKey}";
            context.RecordFields.TryGetValue(altKey, out actual);
        }

        if (
            actual is null
            && string.Equals(fieldKey, "estimatedAmount", StringComparison.OrdinalIgnoreCase)
            && context.EstimatedAmount.HasValue
        )
        {
            actual = context.EstimatedAmount.Value.ToString(CultureInfo.InvariantCulture);
        }
        else if (
            actual is null
            && string.Equals(fieldKey, "targetCloseDate", StringComparison.OrdinalIgnoreCase)
            && context.TargetCloseDate.HasValue
        )
        {
            actual = context.TargetCloseDate.Value.ToString("O", CultureInfo.InvariantCulture);
        }

        return actual;
    }
}
