using System.Collections;
using System.Globalization;
using System.Text.Json;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// The <see cref="IFieldVisibilityEvaluator"/> implementation — Wave 5 row 5.3. See the interface for
/// the combination rule, the malformed-rule policy, and why this type is pure.
/// </summary>
public sealed class FieldVisibilityEvaluator : IFieldVisibilityEvaluator
{
    public FieldVisibilityResult Evaluate(
        IReadOnlyList<FieldVisibilityRuleInput> rules,
        IReadOnlyDictionary<string, object?> valuesByFieldKey)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(valuesByFieldKey);

        if (rules.Count == 0)
        {
            return FieldVisibilityResult.NothingHidden;
        }

        var hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var diagnostics = new List<FieldVisibilityDiagnostic>();

        // Ordered so diagnostics are stable across requests for the same data. Priority first, then
        // RuleId as the tie-break -- without a total order, two rules at the same priority would report
        // in whatever order the repository happened to return them, and a flaky diagnostic is worse
        // than a bare one. Ordering does NOT affect the hidden set: it is an AND over every rule, so
        // the outcome is order-independent by construction (which is exactly why Priority is
        // documented as diagnostic-only).
        foreach (var rule in rules.OrderBy(r => r.Priority).ThenBy(r => r.RuleId))
        {
            // A Permission or Role row reaching here means the R1 creation guard was bypassed (it is
            // application-layer only -- RuleType carries no CHECK constraint). HIDE rather than ignore,
            // for the same reason a malformed payload hides: an administrator authored the row, and
            // showing the field would silently defeat a rule someone wrote. The diagnostic names the
            // real cause instead of misreporting it as an unreadable expression.
            if (rule.RuleType != FieldVisibilityRuleType.Context)
            {
                hidden.Add(rule.TargetFieldKey);
                diagnostics.Add(new FieldVisibilityDiagnostic(
                    rule.TargetFieldKey,
                    rule.RuleId,
                    $"rule type '{rule.RuleType}' is not evaluated here — per-caller visibility is "
                    + "governed by field-level security, not by visibility rules"));
                continue;
            }

            if (!FieldVisibilityExpression.TryParse(rule.ExpressionJson, out var expression, out var reason))
            {
                // Hide, do not skip. See the interface's malformed-rule policy.
                hidden.Add(rule.TargetFieldKey);
                diagnostics.Add(new FieldVisibilityDiagnostic(
                    rule.TargetFieldKey, rule.RuleId, $"rule could not be read: {reason}"));
                continue;
            }

            var condition = expression!.VisibleWhen;

            // A rule whose operand field no longer exists resolves to an absent value, which satisfies
            // only IsEmpty. Deliberate, and the reason is in ruling R2b: rules outlive their fields
            // (deleting a CustomField soft-deletes it and its twin but not the FieldVersion rows), so
            // treating a missing operand as a MATCH would let deleting one field silently hide another.
            var operand = valuesByFieldKey.GetValueOrDefault(condition.FieldKey);

            var (satisfied, failure) = IsSatisfied(operand, condition);
            if (satisfied)
            {
                continue;
            }

            hidden.Add(rule.TargetFieldKey);
            diagnostics.Add(new FieldVisibilityDiagnostic(
                rule.TargetFieldKey,
                rule.RuleId,
                // The operand's VALUE is never included -- only its key and the comparison that
                // failed. Diagnostics travel to logs and to the rule-configuration surface, neither of
                // which is gated on the host record's read permission, so echoing a value here would
                // be a disclosure through a diagnostic channel.
                failure ?? $"'{condition.FieldKey}' does not satisfy "
                           + $"{FieldVisibilityExpression.ToWireOperator(condition.Operator)}"));
        }

        return hidden.Count == 0
            ? FieldVisibilityResult.NothingHidden
            : new FieldVisibilityResult(hidden, diagnostics);
    }

    /// <returns>
    /// <c>satisfied</c> = the field should be VISIBLE per this rule. <c>failure</c> is a specific
    /// reason when one is worth reporting (an incomparable pair), otherwise null for the ordinary
    /// "condition simply did not match" case.
    /// </returns>
    private static (bool Satisfied, string? Failure) IsSatisfied(
        object? operand, FieldVisibilityCondition condition)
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
                    // An absent operand lands here too, and hiding is right: "salary > 1000" cannot be
                    // true of a record with no salary. Reported distinctly from a plain non-match so an
                    // operator can tell a type mismatch from an ordinary false.
                    return (false,
                        $"'{condition.FieldKey}' cannot be ordered against the rule's value "
                        + "(the operand is absent, or the two are not both numeric or both dates)");
                }

                return (condition.Operator == FieldVisibilityOperator.GreaterThan
                    ? comparison > 0
                    : comparison < 0, null);
            }

            default:
                // Unreachable for any parsed operator: TryParse maps a closed wire vocabulary onto this
                // enum, so an unmapped member cannot arrive here. Hides rather than throws, because a
                // 500 on a read path is a worse outcome than a hidden field whose value is preserved.
                return (false, "the rule uses an operator this build cannot evaluate");
        }
    }

    /// <summary>
    /// "No value", matching how <c>IValueTypeHandler.IsEmpty</c> defines it (null or all-whitespace)
    /// and extending it to the collection-shaped types (MultiSelect), whose normalized read projection
    /// is a sequence rather than a scalar.
    /// </summary>
    private static bool IsEmpty(object? operand) =>
        operand switch
        {
            null => true,
            string s => string.IsNullOrWhiteSpace(s),
            // Ordered after `string`, which is itself an IEnumerable -- reversing these two would make
            // every non-empty string report as "not empty" via the wrong branch and, worse, make an
            // all-whitespace string report as non-empty.
            IEnumerable sequence => !sequence.Cast<object?>().Any(item => !IsEmpty(item)),
            _ => false,
        };

    /// <summary>
    /// Equality across a CLR scalar and a JSON comparand. Compares like-for-like where both sides agree
    /// on a kind, and falls back to a case-insensitive trimmed string comparison otherwise.
    ///
    /// Case-insensitive on purpose: every other name-ish comparison in this feature's neighbourhood is
    /// (Tier 1's restricted-field matching, permission resources, entity-type keys), and an operator
    /// authoring <c>"Terminated"</c> against a stored <c>"terminated"</c> means the same rule. The cost
    /// is that two Select options differing only in case cannot be distinguished by a rule, which is
    /// accepted -- such a pair is already indistinguishable to Tier 1's restriction matching.
    /// </summary>
    private static bool AreEqual(object? operand, JsonElement comparand)
    {
        // An absent operand equals nothing. Note this makes `notEquals` TRUE for an absent operand,
        // which is the correct reading of "show B when A is not X" on a record where A was never set.
        if (operand is null)
        {
            return comparand.ValueKind is JsonValueKind.Null;
        }

        switch (comparand.ValueKind)
        {
            case JsonValueKind.True:
            case JsonValueKind.False:
            {
                var wanted = comparand.ValueKind == JsonValueKind.True;
                if (operand is bool actual)
                {
                    return actual == wanted;
                }
                // Booleans arrive as strings from some value-type projections, so accept the textual
                // forms rather than reporting a spurious mismatch.
                return bool.TryParse(AsString(operand), out var parsed) && parsed == wanted;
            }

            case JsonValueKind.Number:
            {
                return TryAsDecimal(operand, out var actual)
                    && comparand.TryGetDecimal(out var wanted)
                    && actual == wanted;
            }

            case JsonValueKind.String:
            {
                var wantedText = comparand.GetString();
                if (wantedText is null)
                {
                    return false;
                }

                // A date operand against a string comparand: compare as dates so "2026-08-19" matches a
                // stored DateOnly regardless of how either side formats. Falls through to text when the
                // comparand is not a date, which is what a Text or Select operand needs.
                if (TryAsDateTime(operand, out var actualDate)
                    && TryParseDateTime(wantedText, out var wantedDate))
                {
                    return actualDate == wantedDate;
                }

                return string.Equals(AsString(operand).Trim(), wantedText.Trim(), StringComparison.OrdinalIgnoreCase);
            }

            case JsonValueKind.Null:
                return false;

            default:
                // Array or object as a scalar comparand: rejected at parse time for the single-arity
                // operators, and an array's ELEMENTS reach here individually for In/NotIn -- so a
                // nested array is the only way to land here, and it matches nothing.
                return false;
        }
    }

    private static bool TryCompareOrdered(object? operand, JsonElement comparand, out int comparison)
    {
        comparison = 0;
        if (operand is null)
        {
            return false;
        }

        if (comparand.ValueKind == JsonValueKind.Number
            && TryAsDecimal(operand, out var actualNumber)
            && comparand.TryGetDecimal(out var wantedNumber))
        {
            comparison = actualNumber.CompareTo(wantedNumber);
            return true;
        }

        if (comparand.ValueKind == JsonValueKind.String
            && TryAsDateTime(operand, out var actualDate)
            && TryParseDateTime(comparand.GetString(), out var wantedDate))
        {
            comparison = actualDate.CompareTo(wantedDate);
            return true;
        }

        // Deliberately NOT falling back to string ordering. Lexicographic comparison of two numbers
        // stored as text ("9" > "10") is the classic silent-wrong-answer bug, and a rule that quietly
        // orders wrong is worse than one that reports it cannot.
        return false;
    }

    private static string AsString(object operand) =>
        operand switch
        {
            string s => s,
            // Invariant culture throughout: a rule authored in one locale must evaluate identically in
            // another, and the stored comparand is invariant JSON.
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => operand.ToString() ?? string.Empty,
        };

    private static bool TryAsDecimal(object operand, out decimal value)
    {
        switch (operand)
        {
            case decimal d: value = d; return true;
            case int i: value = i; return true;
            case long l: value = l; return true;
            case short s: value = s; return true;
            case double dbl: value = (decimal)dbl; return true;
            case float f: value = (decimal)f; return true;
            case bool: value = 0; return false;
            default:
                return decimal.TryParse(
                    AsString(operand), NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }
    }

    private static bool TryAsDateTime(object operand, out DateTime value)
    {
        switch (operand)
        {
            case DateTime dt: value = dt; return true;
            case DateOnly d: value = d.ToDateTime(TimeOnly.MinValue); return true;
            case DateTimeOffset dto: value = dto.UtcDateTime; return true;
            default:
                value = default;
                // Only a STRING operand is probed as a date. Probing a number would make "greaterThan"
                // on a numeric field silently switch to date semantics for values that happen to parse.
                return operand is string text && TryParseDateTime(text, out value);
        }
    }

    private static bool TryParseDateTime(string? text, out DateTime value)
    {
        value = default;
        return !string.IsNullOrWhiteSpace(text)
            && DateTime.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind | DateTimeStyles.AllowWhiteSpaces,
                out value);
    }
}
