using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.3 Backend Task B (pre-plan analysis ruling R5). Color is a plain
/// <c>ValueText</c> scalar, structured after <see cref="PhoneValueTypeHandler"/>'s
/// precedent -- structural grammar validated by a hand-rolled, bounded
/// character check rather than a regex, even though R5 itself explicitly
/// PERMITS one here: a fixed, anchored, short, CODE-owned pattern is exactly
/// what the design spec's §1.1 regex correction allows (what it forbids is a
/// TENANT-authored pattern, e.g. Text's ValidatorKind presets, which is the
/// real ReDoS surface). The hand-rolled form is chosen anyway, purely to stay
/// consistent with this module's own default for a code-owned check this
/// simple -- the same choice Phone/Email already made for their own
/// grammars -- not because R5 requires it.
///
/// GRAMMAR (R5): <c>^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$</c> -- a leading '#'
/// followed by exactly 3 or exactly 6 hex digits. Both the 3-digit shorthand
/// (e.g. <c>#abc</c>) and the 6-digit full form (e.g. <c>#aabbcc</c>) are
/// accepted as two DISTINCT legal shapes -- the shorthand is never expanded
/// to its 6-digit equivalent. Only case is canonicalised (below); shape is
/// not, so <c>#abc</c> and <c>#aabbcc</c> remain two different (both valid)
/// stored strings even though a renderer would treat them as the same
/// colour -- an accepted scope limit, not a bug: R5 requires only that the
/// SAME submitted colour "cannot persist two ways", not that the two
/// shorthand/full shapes be unified into one canonical length; unifying them
/// would be new normalisation logic R5 never asked for.
///
/// CANONICALISATION (R5's own open decision, resolved here): stored
/// LOWERCASE. <c>#AABBCC</c> and <c>#aabbcc</c> are the same colour and must
/// not persist as two different strings for the same submitted shape.
/// Lowercase (over uppercase) was chosen to match this codebase's own
/// existing hex-literal convention: SCRIPE-Frontend's
/// <c>core/ui/rich-text-editor/ColorPickerField.tsx</c> -- the real, mature,
/// accessible picker component the pre-plan analysis names as this type's
/// eventual frontend home -- has its entire 20-swatch palette written in
/// lowercase hex literals (<c>"#3b82f6"</c>, <c>"#000000"</c>, ...), and its
/// own custom-hex input accepts either case with no normalisation of its
/// own. Matching the palette's existing convention avoids a needless case
/// mismatch between what the frontend already writes and what this handler
/// stores, even though this is a backend-only task.
/// </summary>
public sealed class ColorValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public ColorValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Color;

    /// <summary>
    /// FieldConfigType "color" -- a NEW entry in this test suite's
    /// <c>KnownFieldConfigTypes</c> allowlist, unlike Duration (which reuses
    /// "number"), but NOT an invented frontend concept: SCRIPE-Frontend's
    /// generic-form.tsx FieldConfig["type"] union already declares "color"
    /// (verified directly against that file). Nothing branches on it today --
    /// it falls through to a bare native <c>&lt;input type="color"&gt;</c>,
    /// which has no hex entry and no presets (pre-plan R5). Declaring "color"
    /// here is still the honest choice: the union member already exists,
    /// only its real rendering (wiring the mature, accessible
    /// <c>ColorPickerField</c> component behind it, generalised out of the
    /// rich-text-editor's own i18n namespace so CustomFields doesn't leak
    /// editor-specific locale keys) is Frontend Batch C's job -- the same
    /// "declare honestly, defer the concrete UI to Frontend" precedent
    /// Currency's and Time's own Descriptor doc comments already set this
    /// same wave.
    ///
    /// HasPlaceholder: false -- a colour swatch/picker has no text-entry
    /// placeholder concept the way Number/Text do; even the native
    /// <c>&lt;input type="color"&gt;</c> fallback has no placeholder
    /// attribute effect at all. BadgeVariant "default" -- Color fits none of
    /// the established badge families (temporal, numeric-scalar,
    /// free-text-with-structural-constraint), so it reuses "default"
    /// (Select/MultiSelect's own variant) as the neutral choice; badge
    /// variants are not required to be unique.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.color",
            BadgeVariant: "default",
            HasPlaceholder: false,
            HasOptions: false,
            FieldConfigType: "color"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// Trims surrounding whitespace, then checks/normalises the hex-color
    /// grammar via <see cref="TryNormalize"/> -- see this class's own doc
    /// comment for the grammar and the lowercase canonicalisation decision.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var text = scalar?.ToString();
        var trimmed = text?.Trim() ?? string.Empty;

        if (!TryNormalize(trimmed, out var normalized))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.colorInvalid", new { key = definition.Key }]
            );
        }

        return normalized;
    }

    /// <summary>
    /// Hand-rolled equivalent of <c>^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$</c> --
    /// deliberately NOT a compiled Regex, matching Phone/Email's own
    /// precedent for a code-owned structural check this simple (this class's
    /// own doc comment). Leading '#', then exactly 3 or exactly 6 hex-digit
    /// characters and nothing else; lowercases any A-F digit on the way out
    /// (the leading '#' has no case). Never throws for any input, including
    /// an empty/whitespace-only string (fails the length check immediately).
    /// </summary>
    private static bool TryNormalize(string candidate, out string normalized)
    {
        normalized = string.Empty;

        if (candidate.Length is not (4 or 7) || candidate[0] != '#')
        {
            return false;
        }

        var hex = new char[candidate.Length - 1];
        for (var i = 1; i < candidate.Length; i++)
        {
            var c = candidate[i];
            if (c is >= '0' and <= '9' or >= 'a' and <= 'f')
            {
                hex[i - 1] = c;
            }
            else if (c is >= 'A' and <= 'F')
            {
                hex[i - 1] = (char)(c - 'A' + 'a');
            }
            else
            {
                return false;
            }
        }

        normalized = "#" + new string(hex);
        return true;
    }

    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(validatedScalar as string);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
        columns.SetValueCurrencyCode(null);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueText;
}
