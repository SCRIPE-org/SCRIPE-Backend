using CustomFields.Domain.Enums;

namespace CustomFields.Application.VisibilityRules;

/// <summary>
/// One visibility rule, flattened to what evaluation actually needs â€” Wave 5 row 5.3.
/// </summary>
/// <param name="TargetFieldKey">The <c>CustomField.Key</c> this rule governs the visibility of.</param>
/// <param name="ExpressionJson">The raw stored payload. Parsed by the evaluator rather than by the
/// caller so a malformed rule is handled in exactly one place, with one policy.</param>
/// <param name="Priority">Evaluation order for determinism and diagnostics only â€” it does NOT select a
/// winner. See <see cref="IFieldVisibilityEvaluator"/> for the combination rule.</param>
/// <param name="RuleId">Reported in diagnostics so an operator can find the offending row. Never
/// returned to a caller who is not configuring rules.</param>
/// <param name="RuleType">
/// Carried so a non-<c>Context</c> row gets an accurate diagnostic instead of an inaccurate one.
///
/// Ruling R1 refuses <c>Permission</c> and <c>Role</c> rules at creation, because per-caller hiding is
/// field-level security's job. But that refusal is application-layer only â€” <c>RuleType</c> has no CHECK
/// constraint â€” so a hand-inserted or future-version row can still arrive here. Such a row would fail to
/// parse as a Context expression and be reported as "could not be read", which is true but useless.
/// Reporting the actual reason costs one field.
/// </param>
/// <summary>
/// Represents the FieldVisibilityRuleInput type.
/// </summary>
public sealed record FieldVisibilityRuleInput(
    string TargetFieldKey,
    string ExpressionJson,
    int Priority,
    Guid RuleId,
    FieldVisibilityRuleType RuleType = FieldVisibilityRuleType.Context);

/// <summary>Why one field ended up hidden, or why a rule could not be evaluated.</summary>
/// <param name="FieldKey">The target field.</param>
/// <param name="RuleId">The rule that decided it.</param>
/// <param name="Reason">Operator-facing explanation. Never contains a record VALUE â€” see the
/// implementation's note on why.</param>
/// <summary>
/// Represents the FieldVisibilityDiagnostic type.
/// </summary>
public sealed record FieldVisibilityDiagnostic(string FieldKey, Guid RuleId, string Reason);

/// <summary>The outcome of evaluating every rule for one record.</summary>
/// <param name="HiddenFieldKeys">Keys to hide. Case-insensitive.</param>
/// <param name="Diagnostics">One entry per rule that hid a field or failed to parse.</param>
/// <summary>
/// Represents the FieldVisibilityResult type.
/// </summary>
public sealed record FieldVisibilityResult(
    IReadOnlySet<string> HiddenFieldKeys,
    IReadOnlyList<FieldVisibilityDiagnostic> Diagnostics)
{
    /// <summary>The "no rules apply" answer, allocated once â€” the overwhelmingly common case.</summary>
    public static readonly FieldVisibilityResult NothingHidden = new(
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        Array.Empty<FieldVisibilityDiagnostic>());
}

/// <summary>
/// Decides which custom fields are hidden for ONE record, given that record's values â€” Wave 5 row 5.3.
///
/// PURE BY DESIGN
/// --------------
/// No repository, no <c>ICurrentUser</c>, no clock, no I/O. Two reasons this matters rather than being
/// tidiness:
///
///  1. It is the only part of row 5.3 that can be tested exhaustively, and it is where every
///     correctness question lives.
///  2. **Visibility must not depend on the caller.** A <c>Context</c> rule answers "does this field
///     apply to this record", and per-caller hiding is field-level security's job (ruling R1). Giving
///     this type access to <c>ICurrentUser</c> is exactly how the two would get confused, so it cannot
///     reach it. That also closes an inference channel: if a rule's outcome varied with the caller's
///     restrictions, observing whether a field appeared would leak the operand's value.
///
/// THE COMBINATION RULE
/// --------------------
/// A rule states when its target is VISIBLE. **A field is hidden if ANY rule on it is unsatisfied.**
/// So visibility is the AND of every rule's condition, which makes the feature monotone: adding a rule
/// can only hide more, never reveal. <c>Priority</c> orders evaluation so diagnostics are stable; it
/// does not break ties, because there are none to break.
///
/// A MALFORMED OR UNEVALUABLE RULE HIDES ITS FIELD
/// ----------------------------------------------
/// Unparseable payload, unknown version, or an operand that cannot be compared to the comparand â€” all
/// hide the target and emit a diagnostic. This is the conservative direction and it is **free here**,
/// because decision PD-7 guarantees a hidden field's stored value is preserved on save: hiding
/// destroys nothing and is fully reversible by fixing the rule.
///
/// Note this deliberately diverges from Tier 1's restriction resolver, which fails **open** on an
/// unknown resource. That is right there because an unconfigured resource is a normal state. A
/// malformed rule payload is never a normal state â€” an administrator explicitly authored it â€” so
/// ignoring it would silently show a field they asked to hide.
/// </summary>
public interface IFieldVisibilityEvaluator
{
    /// <summary>
    /// Evaluates every rule against one record's values.
    /// </summary>
    /// <param name="rules">Every rule applying to this record's entity type. May be empty.</param>
    /// <param name="valuesByFieldKey">
    /// The record's values, keyed by <c>CustomField.Key</c>. On the write path this MUST be the
    /// post-merge state (the request's value where the key is present, the STORED value where it is
    /// absent) â€” never "absent means empty", which would flip visibility for callers whose restricted
    /// fields the read path omitted. A key missing from this dictionary is treated as an absent value,
    /// which never satisfies an equality or ordering comparison.
    ///
    /// **Must be built with <c>StringComparer.OrdinalIgnoreCase</c>** (ruling R16). Three different key
    /// comparisons coexist in this module â€” the save handler's definition lookup is <c>Ordinal</c>,
    /// Tier 1's restriction sets are <c>OrdinalIgnoreCase</c>, and the DB uniqueness check is
    /// provider-collation-dependent. This evaluator pins to <c>OrdinalIgnoreCase</c> so a field's
    /// restriction status and its use as a rule operand resolve identically, which ruling R7 depends on.
    /// </param>
    /// <remarks>
    /// RELIES ON A CONFIGURATION-TIME INVARIANT (ruling R3a): <b>no rule's operand field is itself the
    /// target of a rule.</b> This is not a stylistic preference â€” a single evaluation pass is only
    /// CORRECT under it.
    ///
    /// If an operand were also a target, it could be hidden and therefore skipped on save, so its
    /// post-merge value would diverge from the value actually committed, and a dependent field's
    /// visibility would be decided against a record state that never existed. Worked counterexample, and
    /// why acyclicity is insufficient to prevent it, in R3a of
    /// <c>reports/SCRIPE_CustomFields_Wave5_Row5.3_VisibilityRules_Pre_Plan_Analysis.md</c>.
    ///
    /// The invariant is enforced where rules are written, not here: this type is pure and cannot see
    /// other rules' targets. If that guard is ever removed, this single-pass evaluation becomes unsound
    /// and must be replaced by iteration to a fixpoint.
    /// </remarks>
    FieldVisibilityResult Evaluate(
        IReadOnlyList<FieldVisibilityRuleInput> rules,
        IReadOnlyDictionary<string, object?> valuesByFieldKey);
}
