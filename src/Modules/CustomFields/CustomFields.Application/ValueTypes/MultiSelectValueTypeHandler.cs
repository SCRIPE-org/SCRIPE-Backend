using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Helpers;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.1 Task 8 (rulings R5, R9). MultiSelect is the module's first
/// ONE-TO-MANY value type -- the parent EntityFieldValue row stays exactly ONE
/// per (owner, definition) per R2 (EntityFieldValueConfiguration's composite
/// unique index is untouched), with multiplicity carried entirely by child rows
/// in EntityFieldValueOption (Task 3). This handler owns only the SCALAR half of
/// that: it validates and writes the shared <c>ValueText</c> column exactly like
/// every other handler. The child-row half (creating/diffing/deleting
/// EntityFieldValueOption rows against <see cref="OptionResolution"/>) is
/// deliberately handler-EXTERNAL (R9.2) -- it lives in
/// SaveEntityCustomFieldValuesCommandHandler's own option-write seam, the same
/// place Select's <c>ValueOptionId</c> resolution already lived before this task
/// and still does.
///
/// <c>ValueText</c> carries the selected options' labels, newline-delimited, in
/// the order the user selected them (NOT FieldOption.SortOrder -- see
/// <see cref="OptionResolution.ResolveMany"/>'s own doc comment). This is R5's
/// dual-write parity carrier AND the D12 label fallback -- exactly the same role
/// ValueText already plays for Select, extended to a list. Newline-delimited is
/// house convention, not invented here: it is CustomField.Options' own wire
/// shape, parsed by <see cref="CustomFieldOptionsParser.ParseOptions"/>, which
/// this handler reuses for both directions (serialise via
/// <c>string.Join('\n', ...)</c>, deserialise via ParseOptions itself) rather
/// than hand-rolling a second splitter.
///
/// R5 requires the serialisation to be BYTE-IDENTICAL on both dual-write targets
/// (CustomFieldValue and EntityFieldValue), because reconciliation's
/// <c>scalarsMatch</c> is raw <c>==</c>. That is satisfied by construction, not
/// by two implementations happening to agree: SaveEntityCustomFieldValuesCommandHandler
/// calls this handler's <see cref="Write"/> TWICE with the exact same
/// <c>validatedScalar</c> (once per <c>ValueColumnWriter</c>, one per entity) --
/// the SAME <see cref="SerializeLabels"/> call runs both times.
/// </summary>
public sealed class MultiSelectValueTypeHandler : IValueTypeHandler
{
    /// <summary>
    /// Hard selection ceiling (R5, R11 -- a code-owned constant, not a config
    /// knob). Derived directly from the two numbers R5/R8 name: <c>ValueText</c>
    /// is capped at 4000 characters (EntityFieldValueConfiguration.cs /
    /// CustomFieldValueConfiguration.cs), and <c>FieldOption.LabelEn</c> is capped
    /// at 200 (FieldOptionConfiguration.cs:15). N newline-joined labels of the
    /// worst-case 200 characters each consume <c>N*200 + (N-1)</c> characters (N
    /// labels, N-1 separating newlines) = <c>201*N - 1</c>. Solving
    /// <c>201*N - 1 &lt;= 4000</c> gives <c>N &lt;= 19.907...</c>, so 19 is the
    /// largest selection count that can NEVER overflow ValueText regardless of
    /// how long the selected labels happen to be (20 * 201 - 1 = 4019 > 4000).
    /// Enforced in <see cref="Validate"/> as a clean validation failure -- never a
    /// truncation, never a database error.
    /// </summary>
    public const int MaxSelections = 19;

    private readonly ILocalizer _l;

    public MultiSelectValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.MultiSelect;

    /// <summary>
    /// Provisional catalog mirror -- no VALUE_TYPE_CATALOG.MultiSelect entry
    /// exists on the frontend yet (Wave 3.1 frontend Tasks 10/11 ship it), so
    /// this is grounded in the plan's own citations rather than an existing
    /// consumer: FieldConfigType "multi-select" is confirmed already real in
    /// generic-form.tsx (pre-plan analysis §4.A, "Needs no change, verified" --
    /// no core union widening needed for it). HasOptions: true is what exercises
    /// Task 4's capability-driven OwnsOptions/ValidateOptionsOwnership and Task
    /// 1's ExpectedHasOptions table -- see this task's own report for whether
    /// that worked with no further edits. HasPlaceholder: true because the same
    /// GenericSelect component MultiSelect will render through already has a
    /// placeholder concept in its multi mode (generic-select.tsx's own
    /// isMultiSelect ? t("components.multiSelect.placeholder") branch).
    /// BadgeVariant "default" reused from Select -- badge variants are not
    /// required to be unique (Text/LongText already share "secondary", Task 7
    /// grouped DateTime with Date's "warning"); MultiSelect is the same
    /// options-owning family as Select.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.multiSelect",
            BadgeVariant: "default",
            HasPlaceholder: true,
            HasOptions: true,
            FieldConfigType: "multi-select"
        );

    /// <summary>
    /// MultiSelect's only valid wire shape is a JSON array of strings -- per
    /// R9.3, this handler does NOT delegate to
    /// <see cref="ValueTypeParsing.ExtractScalar"/>: that helper fails closed on
    /// <c>JsonValueKind.Array</c> BY DESIGN (Task 4 left it untouched
    /// deliberately), and a multi-valued payload has no single-scalar shape to
    /// extract in the first place -- the same reasoning R9.3 gives for
    /// DateTime's object payload, applied here to MultiSelect's array payload.
    /// Each array entry is unwrapped via ExtractScalar individually (reused, not
    /// re-implemented) since a single entry IS a plain scalar once isolated from
    /// the array. A non-string entry (number/bool/null/nested array/object) fails
    /// the WHOLE payload closed rather than silently dropping just that one
    /// entry -- same fail-closed posture DateTime's non-string timeZoneId check
    /// uses. Direct CLR construction (tests, in-process callers) is accepted as
    /// any <see cref="IReadOnlyList{T}"/> of string passed straight through, the
    /// same "raw CLR primitives ... the handler unwraps either" convention every
    /// other handler's Parse already follows.
    /// </summary>
    public (object? Scalar, bool WasExtractable) Parse(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is IReadOnlyList<string> direct)
        {
            return (direct, true);
        }

        if (raw is not JsonElement element)
        {
            // Some other CLR shape entirely (e.g. a bare string/number, the way a
            // scalar type would receive it) -- MultiSelect has no single-scalar
            // wire shape, so this can never be a valid payload.
            return (null, false);
        }

        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return (null, true);
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            return (null, false);
        }

        var labels = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            var (itemScalar, itemExtractable) = ValueTypeParsing.ExtractScalar(item);
            if (!itemExtractable || itemScalar is not string label)
            {
                // A non-string array entry can never be a valid option label --
                // fail the WHOLE payload closed rather than silently dropping
                // just that one entry into a shorter, different selection set.
                return (null, false);
            }

            labels.Add(label);
        }

        return (labels, true);
    }

    /// <summary>
    /// R9.4: <c>[]</c> is empty, same as null -- an explicitly-submitted empty
    /// array means "no selections" exactly like an absent/blank scalar means
    /// "no value" for every other type. Anything else (a non-empty list) is NOT
    /// empty and must reach Validate.
    /// </summary>
    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is IReadOnlyList<string> list && list.Count == 0);

    /// <summary>
    /// Validates the submitted labels against the SAME allowed-list Select
    /// checks (<c>definition.Options</c>, via
    /// <see cref="CustomFieldOptionsParser.ParseOptions"/>) -- MultiSelect's
    /// Options string is authored and stored identically to Select's (PD-3/R1:
    /// only the STORED value's cardinality differs, not the option-list
    /// authoring). Three failure modes, each a clean validation error:
    /// (1) more than <see cref="MaxSelections"/> labels submitted; (2) a label
    /// not present in the allowed list (reuses Select's own
    /// <c>selectInvalidOption</c> message -- same concept, same wording); (3) the
    /// same label submitted twice (a MultiSelect value is a SET, not a
    /// multiset -- selecting "Red" twice has no meaning a single "Red" doesn't
    /// already carry, and allowing it would silently waste one of the 19 slots
    /// R5's storage ceiling grants). Comparison stays ordinal, matching Select's
    /// own deliberate case-sensitivity ruling.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var submitted = scalar as IReadOnlyList<string> ?? Array.Empty<string>();

        if (submitted.Count > MaxSelections)
        {
            return Error.Validation(
                ErrorCodes.MaxLength,
                _l[
                    "customFields.values.multiSelectTooManySelections",
                    new { key = definition.Key, max = MaxSelections }
                ]
            );
        }

        var allowed = CustomFieldOptionsParser.ParseOptions(definition.Options);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var validated = new List<string>(submitted.Count);

        foreach (var raw in submitted)
        {
            var trimmed = raw?.Trim() ?? string.Empty;

            if (!allowed.Contains(trimmed, StringComparer.Ordinal))
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l[
                        "customFields.values.selectInvalidOption",
                        new { value = trimmed, key = definition.Key }
                    ]
                );
            }

            if (!seen.Add(trimmed))
            {
                return Error.Validation(
                    ErrorCodes.Unique,
                    _l[
                        "customFields.values.multiSelectDuplicateOption",
                        new { value = trimmed, key = definition.Key }
                    ]
                );
            }

            validated.Add(trimmed);
        }

        return (object?)(IReadOnlyList<string>)validated;
    }

    /// <summary>
    /// Writes ONLY ValueText (R5's serialised label list) and explicitly nulls
    /// every other column, same "exactly one column populated per row"
    /// invariant LongText's Write makes explicit. Does NOT touch
    /// <c>ValueOptionId</c> or the EntityFieldValueOption child table -- that is
    /// SaveEntityCustomFieldValuesCommandHandler's option-write seam's job
    /// (R9.2), using <see cref="OptionResolution"/> against this SAME
    /// validatedScalar.
    /// </summary>
    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        var labels = validatedScalar as IReadOnlyList<string>;
        columns.SetValueText(SerializeLabels(labels));
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
    }

    /// <summary>
    /// R5's ONE serialiser. Called from BOTH dual-write targets via the
    /// identical <see cref="Write"/> call SaveEntityCustomFieldValuesCommandHandler
    /// already makes twice (once per ValueColumnWriter, one per entity) with the
    /// SAME validatedScalar -- byte-identical by construction, not by two
    /// implementations happening to agree, which is what R5 requires since
    /// reconciliation's <c>scalarsMatch</c> is raw <c>==</c>. Public and static so
    /// a future caller (e.g. Task 9's reconciliation extension) that needs to
    /// reproduce this exact join, rather than re-deriving it, can call it
    /// directly instead of hand-rolling a second <c>string.Join</c>.
    /// </summary>
    public static string? SerializeLabels(IReadOnlyList<string>? labels) =>
        labels is null || labels.Count == 0 ? null : string.Join('\n', labels);

    /// <summary>
    /// Read-side companion to <see cref="SerializeLabels"/>, reusing
    /// <see cref="CustomFieldOptionsParser.ParseOptions"/> (the SAME parser
    /// Select's own Options string already goes through) rather than a second
    /// hand-rolled splitter. Returns the label array ValueText encodes -- the
    /// D12 fallback shape, not the child rows' ids (Project only ever sees the
    /// 7 shared scalar columns, per R9.2, so it cannot resolve FieldOption ids;
    /// a caller that needs ids reads the child table directly, which is out of
    /// this handler's -- and this task's -- scope, see the task report).
    /// </summary>
    public object? Project(ValueColumnReader columns) =>
        string.IsNullOrEmpty(columns.ValueText)
            ? null
            : CustomFieldOptionsParser.ParseOptions(columns.ValueText);
}
