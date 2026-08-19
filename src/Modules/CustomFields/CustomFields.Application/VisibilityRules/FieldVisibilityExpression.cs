using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// The parsed shape of a <c>Context</c> <c>FieldVisibilityRule.ExpressionJson</c> — Wave 5 row 5.3.
///
/// WHY THIS TYPE EXISTS AT ALL
/// ---------------------------
/// <c>FieldVisibilityRule.ExpressionJson</c> shipped in Wave 1.1 as unbounded text whose "shape is
/// per-RuleType and not yet defined" (the entity's own doc comment). Nothing has ever parsed it —
/// there is no <c>JsonSerializer</c> call anywhere else in this module. Row 5.3 defines that shape,
/// and this file is the single place that knows it.
///
/// THE SHAPE
/// ---------
/// <code>
/// { "version": 1, "visibleWhen": { "fieldKey": "status", "operator": "equals", "value": "terminated" } }
/// </code>
///
/// **A rule states when the field IS VISIBLE, not when it is hidden.** That is how an administrator
/// phrases it ("show Termination Reason when Status is Terminated"), it is the industry idiom for this
/// feature, and it makes the combination rule in <see cref="IFieldVisibilityEvaluator"/> monotone:
/// a field is visible only if EVERY rule on it is satisfied, so adding a rule can only ever hide
/// more, never reveal. A "hiddenWhen" phrasing would make an added rule able to reveal a field, which
/// is a surprising direction for a hiding feature.
///
/// WHY <c>version</c> IS PRESENT FROM THE FIRST ROW WRITTEN
/// ------------------------------------------------------
/// Row 5.3 deliberately restricts operands to other CUSTOM FIELDS on the same record (decision PD-8),
/// because widening them to built-in record properties needs a per-entity-type property reader across
/// ~14 modules and re-engages prerequisite P-1. That widening is expected, so the envelope carries a
/// version now: a v2 payload naming a built-in operand can then be added without rewriting rows
/// written today. An unrecognised version does not parse — see <see cref="TryParse"/>.
///
/// OPERANDS ARE NAMED BY <c>CustomField.Key</c>, NOT BY ID
/// -----------------------------------------------------
/// The value payload and Tier 1's field-level restrictions are both keyed on <c>Key</c>, so a rule
/// that referenced an id would need a translation step on the hottest read path and would not survive
/// being read by the client (which only ever sees keys). Keys are stable and unique per
/// (tenant, entity type).
/// </summary>
public sealed record FieldVisibilityExpression(int Version, FieldVisibilityCondition VisibleWhen)
{
    /// <summary>The only payload version this build understands. See the class doc for why it exists.</summary>
    public const int CurrentVersion = 1;

    /// <summary>
    /// Case-insensitive property matching, because the payload is hand-authorable by an operator
    /// through the admin UI's JSON escape hatch and a casing mismatch is not a meaningful failure.
    /// Deliberately does NOT set <c>AllowTrailingCommas</c> or comment skipping: a payload this
    /// module wrote should be strict JSON, and accepting sloppier input here only widens what the
    /// write-side validator must later accept forever.
    /// </summary>
    private static readonly JsonSerializerOptions ParseOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Parses one <c>ExpressionJson</c>. Returns false with a human-readable
    /// <paramref name="failureReason"/> rather than throwing, because this method has two callers
    /// with different needs: the write path turns the reason into a localized validation error, and
    /// the read path logs it and hides the field (see <see cref="IFieldVisibilityEvaluator"/> for why
    /// hiding is the safe direction on a malformed rule).
    /// </summary>
    public static bool TryParse(
        string? expressionJson,
        out FieldVisibilityExpression? expression,
        out string? failureReason)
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
                expressionJson, ParseOptions);
        }
        catch (JsonException ex)
        {
            // The message is surfaced to an administrator who authored the payload, so the parser's
            // own position information is genuinely useful here. It describes the submitted document
            // only -- it echoes no stored record value.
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

        // Operators split into three arities, and mismatching them is the most likely authoring
        // mistake. Rejected at parse time so it can never reach evaluation, where the only available
        // response would be to hide the field for a reason nobody can see.
        var arity = OperatorArity(op);
        var hasValue = condition.Value is { ValueKind: not JsonValueKind.Undefined and not JsonValueKind.Null };

        switch (arity)
        {
            case ConditionArity.None when hasValue:
                failureReason = $"operator '{condition.Operator}' takes no 'value'";
                return false;
            case ConditionArity.Single when !hasValue:
                failureReason = $"operator '{condition.Operator}' requires a 'value'";
                return false;
            case ConditionArity.List when !hasValue || condition.Value!.Value.ValueKind != JsonValueKind.Array:
                failureReason = $"operator '{condition.Operator}' requires 'value' to be an array";
                return false;
            case ConditionArity.List when condition.Value!.Value.GetArrayLength() == 0:
                failureReason = $"operator '{condition.Operator}' requires a non-empty 'value' array";
                return false;
        }

        expression = new FieldVisibilityExpression(
            payload.Version,
            new FieldVisibilityCondition(
                condition.FieldKey!.Trim(),
                op,
                // Clone() is BELT-AND-BRACES here, not load-bearing -- and that was established by
                // mutation, not assumed. Deleting it fails no test, because
                // JsonSerializer.Deserialize into a `JsonElement` property already materializes a
                // standalone element rather than a window onto a transient document. The hazard it
                // guards is real only for the JsonDocument.Parse + RootElement shape, which this
                // method could plausibly be refactored to one day.
                //
                // Kept because it is free and the refactor it protects against is silent. Documented
                // as redundant so nobody later "proves" it is required by reading this comment.
                hasValue ? condition.Value!.Value.Clone() : null));
        return true;
    }

    /// <summary>Serializes back to the canonical shape — used by tests and by the admin API's echo.</summary>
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
            });

    private static bool TryParseOperator(string? wire, out FieldVisibilityOperator op)
    {
        // An explicit closed map rather than Enum.TryParse: the wire vocabulary is a contract, and
        // Enum.TryParse would silently accept "1" and every future enum member added for internal
        // use, turning an enum edit into an accidental API change.
        switch (wire?.Trim().ToLowerInvariant())
        {
            case "equals": op = FieldVisibilityOperator.Equals; return true;
            case "notequals": op = FieldVisibilityOperator.NotEquals; return true;
            case "isempty": op = FieldVisibilityOperator.IsEmpty; return true;
            case "isnotempty": op = FieldVisibilityOperator.IsNotEmpty; return true;
            case "in": op = FieldVisibilityOperator.In; return true;
            case "notin": op = FieldVisibilityOperator.NotIn; return true;
            case "greaterthan": op = FieldVisibilityOperator.GreaterThan; return true;
            case "lessthan": op = FieldVisibilityOperator.LessThan; return true;
            default: op = default; return false;
        }
    }

    /// <summary>The wire name for an operator. Public because the read contract ships rules to the
    /// client for live re-evaluation on the create form (ruling R10), so this vocabulary is part of the
    /// API surface rather than a private detail.</summary>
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
            // Unreachable for any real member. Throwing rather than returning a placeholder because a
            // silently wrong operator string would round-trip into a rule that evaluates differently
            // than the one authored.
            _ => throw new ArgumentOutOfRangeException(nameof(op), op, "unmapped visibility operator"),
        };

    /// <summary>How many comparands an operator takes. Public so a validation surface can describe the
    /// requirement without duplicating the mapping.</summary>
    public static ConditionArity OperatorArity(FieldVisibilityOperator op) =>
        op switch
        {
            FieldVisibilityOperator.IsEmpty or FieldVisibilityOperator.IsNotEmpty => ConditionArity.None,
            FieldVisibilityOperator.In or FieldVisibilityOperator.NotIn => ConditionArity.List,
            _ => ConditionArity.Single,
        };

    /// <summary>Comparand arity of an operator.</summary>
    public enum ConditionArity
    {
        None,
        Single,
        List,
    }

    /// <summary>Wire shape, separate from the validated <see cref="FieldVisibilityExpression"/> so the
    /// public type cannot be constructed in an unvalidated state.</summary>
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

/// <summary>One validated condition: the operand field, the comparison, and the comparand.</summary>
/// <param name="FieldKey">The <c>CustomField.Key</c> whose value is compared. Never the rule's own target — see ruling R8 (no self-reference).</param>
/// <param name="Operator">The comparison to apply.</param>
/// <param name="Value">The comparand, or null for the zero-arity operators. A cloned <see cref="JsonElement"/>, safe to read after parsing.</param>
public sealed record FieldVisibilityCondition(
    string FieldKey,
    FieldVisibilityOperator Operator,
    JsonElement? Value);

/// <summary>
/// The closed comparison vocabulary for a v1 <c>Context</c> rule.
///
/// Closed on purpose. An open expression language on this path would be evaluated against live record
/// values on every read of every record, so every member here is one that can be evaluated in constant
/// time with no allocation surprises and tested exhaustively. Anything richer (arithmetic, nesting,
/// cross-field comparison) is a later version of the payload envelope, not an operator bolted on here.
/// </summary>
public enum FieldVisibilityOperator
{
    /// <summary>Operand equals the comparand. Strings compare case-insensitively — see FieldVisibilityEvaluator.</summary>
    Equals = 0,

    /// <summary>Operand does not equal the comparand.</summary>
    NotEquals = 1,

    /// <summary>Operand has no value. Takes no comparand.</summary>
    IsEmpty = 2,

    /// <summary>Operand has any value. Takes no comparand.</summary>
    IsNotEmpty = 3,

    /// <summary>Operand equals at least one member of the comparand array.</summary>
    In = 4,

    /// <summary>Operand equals no member of the comparand array.</summary>
    NotIn = 5,

    /// <summary>Operand is strictly greater than the comparand. Numeric and date operands only.</summary>
    GreaterThan = 6,

    /// <summary>Operand is strictly less than the comparand. Numeric and date operands only.</summary>
    LessThan = 7,
}
