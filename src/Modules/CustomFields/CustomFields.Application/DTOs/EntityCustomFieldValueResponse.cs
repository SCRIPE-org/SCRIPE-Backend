using System.Text.Json;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// One <c>Context</c> visibility rule, shipped to the client so a form can re-evaluate visibility
/// live as the user types -- Wave 5 row 5.3, ruling R10.
///
/// WHY THE RULE TRAVELS, AND NOT JUST AN EVALUATED FLAG
/// ---------------------------------------------------
/// This is forced, not a preference. The create-form request carries no owner id, so the server loads
/// no values and every sibling is null -- meaning every conditional field evaluates to hidden and
/// would STAY hidden forever, because the server cannot re-evaluate as the user fills the form. So the
/// client needs the rule itself.
///
/// The client's evaluation is RENDERING ONLY. The server still nulls hidden values on read and
/// preserves them on save; this is the same defence-in-depth relationship Tier 1's client-side column
/// filtering has to its server-side filter.
///
/// The rule's TARGET is implicit: it is the field whose response carries this rule.
/// </summary>
/// <param name="OperandFieldKey">The <c>Key</c> of the field whose value is compared.</param>
/// <param name="Operator">The comparison, in the wire vocabulary (<c>equals</c>, <c>in</c>, ...).</param>
/// <param name="Value">The comparand, or null for the zero-arity operators.</param>
/// <param name="Priority">Evaluation order, for determinism only. It does not select a winner:
/// a field is visible only if EVERY rule on it is satisfied.</param>
/// <summary>
/// Represents the FieldVisibilityRuleDescriptor type.
/// </summary>
public sealed record FieldVisibilityRuleDescriptor(
    string OperandFieldKey,
    string Operator,
    JsonElement? Value,
    int Priority
);

/// <summary>
/// One entity type's custom-field definition merged with its stored value (if any)
/// for a specific owner record, or with Value = null when listing definitions for
/// a not-yet-created record (the create-form shape). Value's runtime JSON type
/// follows ValueType: string (Text/Select), number (Number), boolean (Boolean),
/// ISO-8601 UTC string (Date), or null.
/// </summary>
public sealed record EntityCustomFieldValueResponse(
    string CustomFieldId,
    string Key,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    string[]? Options,
    /// <summary>
    /// Arabic option labels, positionally aligned with <c>Options</c> — entry N here labels entry N
    /// there. Null when the field has no Arabic translations at all; individual entries may be
    /// missing when only some options are translated, and those fall back to English.
    ///
    /// Deliberately a PARALLEL array rather than a list of pairs: the submitted VALUE of a Select is
    /// its English label (that is what the write-side validator matches against, and what is stored),
    /// so the English list must stay exactly as it is. Arabic is presentation layered on top.
    /// </summary>
    string[]? OptionsAr,
    int SortOrder,
    object? Value,
    /// <summary>
    /// True when a visibility rule hides this field for THIS record's current state, in which case
    /// <c>Value</c> is null regardless of what is stored. Wave 5 row 5.3.
    ///
    /// The field is reported rather than omitted -- unlike a field-level-security restriction, which
    /// IS omitted. The distinction is deliberate: a restricted field is one the caller may never see,
    /// so the client must not learn it exists; a hidden field is one the caller may see whenever the
    /// record's own data makes it applicable, so the client needs to know about it in order to reveal
    /// it when the operand changes.
    /// </summary>
    bool IsHidden = false,
    /// <summary>
    /// Every rule governing this field, so the client can re-evaluate live. Empty when the field has
    /// no rules. See <see cref="FieldVisibilityRuleDescriptor"/> for why the rules travel rather than
    /// only their evaluated outcome.
    /// </summary>
    IReadOnlyList<FieldVisibilityRuleDescriptor>? VisibilityRules = null,
    /// <summary>
    /// For a reference field (EntityReference/UserReference), the entity type its picker should offer —
    /// the key to put straight into <c>GET /api/v1/entity-lookup/{entityTypeKey}</c>. Null for every
    /// other value type, and null for an EntityReference field left unpinned, where the target
    /// genuinely is not knowable from the definition and the client must keep naming it per value.
    ///
    /// <para>
    /// THIS IS DEFINITION METADATA, NOT PART OF <c>Value</c>, and the separation is the point. A
    /// populated <c>Value</c> already carries the target type it actually points at, which is what makes
    /// a historical reference readable after the definition is re-pointed. This says what a NEW value
    /// may point at. An EMPTY reference field has no Value at all, so before this existed a picker had
    /// nothing to go on and had to be hardcoded per field or offer the whole entity-type list.
    /// </para>
    ///
    /// <para>
    /// A UserReference field reports <c>identity.customer-account</c> even when unpinned: its allowlist has exactly
    /// one member, so the answer is known from code without any configuration. Reported at the SAME
    /// resolution as a pinned EntityReference so a client needs one code path, not two.
    /// </para>
    /// </summary>
    string? ReferenceTargetEntityTypeKey = null,
    FieldSensitivity Sensitivity = FieldSensitivity.None,
    bool IsMasked = false
);
