using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// Parsed expression representing a dynamic context visibility rule for custom fields.
///
/// A visibility rule specifies when a target field is visible based on another field's value:
/// { "version": 1, "visibleWhen": { "fieldKey": "status", "operator": "equals", "value": "active" } }
///
/// Rules specify visibility conditions rather than hiding conditions so that multiple rules
/// compose conjunctively (AND logic): all conditions must be satisfied for the field to remain visible.
/// </summary>
public sealed record FieldVisibilityExpression(int Version, FieldVisibilityCondition VisibleWhen)
{
    /// <summary>The supported expression schema version.</summary>
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions ParseOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Parses a JSON expression string into a strongly-typed <see cref="FieldVisibilityExpression"/>.
    /// Returns false with a descriptive failure message if JSON syntax is invalid or schema is violated.
    /// </summary>
    public static bool TryParse(
        string? expressionJson,
        out FieldVisibilityExpression? expression,
        out string? failureReason
    )
    {
        expression = null;
        failureReason = null;

        if (string.IsNullOrWhiteSpace(expressionJson))
        {
            failureReason = "the expression is empty";
            return false;
        }

        FieldVisibilityExpressionPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<FieldVisibilityExpressionPayload>(
                expressionJson,
                ParseOptions
            );
        }
        catch (JsonException ex)
        {
            failureReason = $"the expression is not valid JSON ({ex.Message})";
            return false;
        }

        if (payload is null)
        {
            failureReason = "the expression is not valid JSON";
            return false;
        }

        if (payload.Version != CurrentVersion)
        {
            failureReason =
                $"unsupported expression version {payload.Version} (this build understands {CurrentVersion})";
            return false;
        }

        var condition = payload.VisibleWhen;
        if (condition is null)
        {
            failureReason = "the expression has no 'visibleWhen' condition";
            return false;
        }

        if (string.IsNullOrWhiteSpace(condition.FieldKey))
        {
            failureReason = "the condition names no 'fieldKey'";
            return false;
        }

        if (!TryParseOperator(condition.Operator, out var op))
        {
            failureReason = $"unknown operator '{condition.Operator}'";
            return false;
        }

        var arity = OperatorArity(op);
        var hasValue =
            condition.Value is
            { ValueKind: not JsonValueKind.Undefined and not JsonValueKind.Null };

        switch (arity)
        {
            case ConditionArity.None when hasValue:
                failureReason = $"operator '{condition.Operator}' takes no 'value'";
                return false;
            case ConditionArity.Single when !hasValue:
                failureReason = $"operator '{condition.Operator}' requires a 'value'";
                return false;
            case ConditionArity.List
                when !hasValue || condition.Value!.Value.ValueKind != JsonValueKind.Array:
                failureReason = $"operator '{condition.Operator}' requires 'value' to be an array";
                return false;
            case ConditionArity.List when condition.Value!.Value.GetArrayLength() == 0:
                failureReason =
                    $"operator '{condition.Operator}' requires a non-empty 'value' array";
                return false;
        }

        expression = new FieldVisibilityExpression(
            payload.Version,
            new FieldVisibilityCondition(
                condition.FieldKey!.Trim(),
                op,
                hasValue ? condition.Value!.Value.Clone() : null
            )
        );
        return true;
    }

    /// <summary>Serializes the expression back to canonical JSON format.</summary>
    public string ToJson() =>
        JsonSerializer.Serialize(
            new FieldVisibilityExpressionPayload
            {
                Version = Version,
                VisibleWhen = new FieldVisibilityConditionPayload
                {
                    FieldKey = VisibleWhen.FieldKey,
                    Operator = ToWireOperator(VisibleWhen.Operator),
                    Value = VisibleWhen.Value,
                },
            }
        );

    private static bool TryParseOperator(string? wire, out FieldVisibilityOperator op)
    {
        switch (wire?.Trim().ToLowerInvariant())
        {
            case "equals":
                op = FieldVisibilityOperator.Equals;
                return true;
            case "notequals":
                op = FieldVisibilityOperator.NotEquals;
                return true;
            case "isempty":
                op = FieldVisibilityOperator.IsEmpty;
                return true;
            case "isnotempty":
                op = FieldVisibilityOperator.IsNotEmpty;
                return true;
            case "in":
                op = FieldVisibilityOperator.In;
                return true;
            case "notin":
                op = FieldVisibilityOperator.NotIn;
                return true;
            case "greaterthan":
                op = FieldVisibilityOperator.GreaterThan;
                return true;
            case "lessthan":
                op = FieldVisibilityOperator.LessThan;
                return true;
            default:
                op = default;
                return false;
        }
    }

    /// <summary>Gets the canonical wire string representation for a visibility operator.</summary>
    public static string ToWireOperator(FieldVisibilityOperator op) =>
        op switch
        {
            FieldVisibilityOperator.Equals => "equals",
            FieldVisibilityOperator.NotEquals => "notEquals",
            FieldVisibilityOperator.IsEmpty => "isEmpty",
            FieldVisibilityOperator.IsNotEmpty => "isNotEmpty",
            FieldVisibilityOperator.In => "in",
            FieldVisibilityOperator.NotIn => "notIn",
            FieldVisibilityOperator.GreaterThan => "greaterThan",
            FieldVisibilityOperator.LessThan => "lessThan",
            _ => throw new ArgumentOutOfRangeException(
                nameof(op),
                op,
                "unmapped visibility operator"
            ),
        };

    /// <summary>Returns the comparand arity expected by the operator.</summary>
    public static ConditionArity OperatorArity(FieldVisibilityOperator op) =>
        op switch
        {
            FieldVisibilityOperator.IsEmpty or FieldVisibilityOperator.IsNotEmpty =>
                ConditionArity.None,
            FieldVisibilityOperator.In or FieldVisibilityOperator.NotIn => ConditionArity.List,
            _ => ConditionArity.Single,
        };

    /// <summary>Describes whether an operator expects zero, one, or a list of values.</summary>
    /// <summary>
    /// Represents the ConditionArity type.
    /// </summary>
    public enum ConditionArity
    {
        None,
        Single,
        List,
    }

    private sealed class FieldVisibilityExpressionPayload
    {
        [JsonPropertyName("version")]
        public int Version { get; set; }

        [JsonPropertyName("visibleWhen")]
        public FieldVisibilityConditionPayload? VisibleWhen { get; set; }
    }

    private sealed class FieldVisibilityConditionPayload
    {
        [JsonPropertyName("fieldKey")]
        public string? FieldKey { get; set; }

        [JsonPropertyName("operator")]
        public string? Operator { get; set; }

        [JsonPropertyName("value")]
        public JsonElement? Value { get; set; }
    }
}
