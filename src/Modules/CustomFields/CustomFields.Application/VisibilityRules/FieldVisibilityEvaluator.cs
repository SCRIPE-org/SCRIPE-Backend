using System.Collections;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// Evaluates dynamic visibility rules across custom fields for a given record.
/// Determines which fields should be conditionally hidden based on context and current field values.
/// </summary>
public sealed partial class FieldVisibilityEvaluator : IFieldVisibilityEvaluator
{
    public FieldVisibilityResult Evaluate(
        IReadOnlyList<FieldVisibilityRuleInput> rules,
        IReadOnlyDictionary<string, object?> valuesByFieldKey
    )
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(valuesByFieldKey);

        if (rules.Count == 0)
        {
            return FieldVisibilityResult.NothingHidden;
        }

        var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var diagnostics = new List<FieldVisibilityDiagnostic>();

        // Order rules so diagnostics are deterministic and stable across executions.
        foreach (var rule in rules.OrderBy(r => r.Priority).ThenBy(r => r.RuleId))
        {
            if (rule.RuleType != FieldVisibilityRuleType.Context)
            {
                hidden.Add(rule.TargetFieldKey);
                diagnostics.Add(
                    new FieldVisibilityDiagnostic(
                        rule.TargetFieldKey,
                        rule.RuleId,
                        $"rule type '{rule.RuleType}' is not evaluated here — per-caller visibility is "
                            + "governed by field-level security, not by visibility rules"
                    )
                );
                continue;
            }

            if (
                !FieldVisibilityExpression.TryParse(
                    rule.ExpressionJson,
                    out var expression,
                    out var reason
                )
            )
            {
                hidden.Add(rule.TargetFieldKey);
                diagnostics.Add(
                    new FieldVisibilityDiagnostic(
                        rule.TargetFieldKey,
                        rule.RuleId,
                        $"rule could not be read: {reason}"
                    )
                );
                continue;
            }

            var condition = expression!.VisibleWhen;
            var operand = valuesByFieldKey.GetValueOrDefault(condition.FieldKey);

            var (satisfied, failure) = IsSatisfied(operand, condition);
            if (satisfied)
            {
                continue;
            }

            hidden.Add(rule.TargetFieldKey);
            diagnostics.Add(
                new FieldVisibilityDiagnostic(
                    rule.TargetFieldKey,
                    rule.RuleId,
                    failure
                        ?? $"'{condition.FieldKey}' does not satisfy "
                            + $"{FieldVisibilityExpression.ToWireOperator(condition.Operator)}"
                )
            );
        }

        return hidden.Count == 0
            ? FieldVisibilityResult.NothingHidden
            : new FieldVisibilityResult(hidden, diagnostics);
    }

    /// <summary>
    /// Evaluates whether a specific field visibility condition is satisfied by the current operand value.
    /// </summary>
    private static (bool Satisfied, string? Failure) IsSatisfied(
        object? operand,
        FieldVisibilityCondition condition
    )
    {
        switch (condition.Operator)
        {
            case FieldVisibilityOperator.IsEmpty:
                return (IsEmpty(operand), null);

            case FieldVisibilityOperator.IsNotEmpty:
                return (!IsEmpty(operand), null);

            case FieldVisibilityOperator.Equals:
            case FieldVisibilityOperator.NotEquals:
            {
                var equal = AreEqual(operand, condition.Value!.Value);
                var wanted = condition.Operator == FieldVisibilityOperator.Equals;
                return (equal == wanted, null);
            }

            case FieldVisibilityOperator.In:
            case FieldVisibilityOperator.NotIn:
            {
                var anyMatch = false;
                foreach (var candidate in condition.Value!.Value.EnumerateArray())
                {
                    if (AreEqual(operand, candidate))
                    {
                        anyMatch = true;
                        break;
                    }
                }
                var wanted = condition.Operator == FieldVisibilityOperator.In;
                return (anyMatch == wanted, null);
            }

            case FieldVisibilityOperator.GreaterThan:
            case FieldVisibilityOperator.LessThan:
            {
                if (!TryCompareOrdered(operand, condition.Value!.Value, out var comparison))
                {
                    return (
                        false,
                        $"'{condition.FieldKey}' cannot be ordered against the rule's value "
                            + "(the operand is absent, or the two are not both numeric or both dates)"
                    );
                }

                return (
                    condition.Operator == FieldVisibilityOperator.GreaterThan
                        ? comparison > 0
                        : comparison < 0,
                    null
                );
            }

            default:
                return (false, "the rule uses an operator this build cannot evaluate");
        }
    }

    /// <summary>
    /// Determines whether the operand represents an empty or missing value.
    /// Supports scalars, strings, and collections (such as MultiSelect).
    /// </summary>
    private static bool IsEmpty(object? operand) =>
        operand switch
        {
            null => true,
            string s => string.IsNullOrWhiteSpace(s),
            IEnumerable sequence => !sequence.Cast<object?>().Any(item => !IsEmpty(item)),
            _ => false,
        };
}
