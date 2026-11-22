using System.Globalization;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 2 (ruling R2). Rating is a plain <c>ValueNumber</c>
/// scalar, structured after <see cref="NumberValueTypeHandler"/>'s precedent,
/// with an integer-and-range check layered on the same
/// <see cref="TryToDecimal"/> parse -- NOT a new parser (pattern notes trap
/// §4.7).
///
/// RANGE (R2): 1 to <see cref="MaxRating"/> (5) inclusive. <see cref="MaxRating"/>
/// is a HARDCODED handler constant, following
/// <see cref="MultiSelectValueTypeHandler.MaxSelections"/>'s precedent
/// exactly: R11 still forbids per-type config knobs while
/// <c>FieldVersion.ConfigJson</c> remains inert, so the ceiling cannot live in
/// tenant config. Unlike MaxSelections (arithmetically derived from
/// ValueText's 4000-char cap and FieldOption.LabelEn's 200-char cap), there is
/// no in-repo quantity to derive 5 from -- it is recorded here as a PRODUCT
/// JUDGMENT (the overwhelming industry default for a star/Likert rating
/// scale), not dressed up as arithmetic it isn't.
///
/// INTEGER-ONLY (R2): a real divergence from
/// <see cref="NumberValueTypeHandler.Validate"/>, which accepts any decimal.
/// <c>3.5</c> is not a valid rating. Enforced by comparing the parsed decimal
/// to <see cref="decimal.Truncate(decimal)"/> of itself -- a genuinely
/// fractional value fails that comparison -- rather than writing a second
/// parser; this is the same <see cref="TryToDecimal"/> parse
/// <see cref="NumberValueTypeHandler"/> already uses, with one more
/// comparison layered on top (pattern notes: "layer an integer-and-range
/// check on the same TryToDecimal parse").
///
/// ZERO (R2's own open question, decided here): 0 is INVALID, not "unrated".
/// "Unrated" -- no rating given at all -- is represented exclusively by
/// <see cref="IsEmpty"/> returning true for a null/blank scalar, the same
/// convention every other scalar handler in this module uses; per this
/// module's own contract, <c>Validate</c> is never even called when
/// <c>IsEmpty</c> returns true (D32). A rating of 0 is a scalar that WAS
/// submitted -- an explicit JSON number 0, or the string "0" -- so it is not
/// null and not a whitespace string, meaning <see cref="IsEmpty"/> correctly
/// returns false for it and it reaches <see cref="Validate"/>, which rejects
/// it as outside the 1-5 range with the same message a 6 or a 3.5 would get.
/// This is deliberate: conflating "the field was left blank" with "the field
/// was explicitly set to 0" would silently accept a value no star/Likert UI
/// can even render (there is no 0-star selection state) as if it meant
/// nothing was chosen, hiding a real client-side bug behind a false success.
/// </summary>
public sealed class RatingValueTypeHandler : IValueTypeHandler
{
    /// <summary>
    /// Hard rating ceiling (R2) -- a code-owned constant, not a config knob,
    /// same precedent as <see cref="MultiSelectValueTypeHandler.MaxSelections"/>.
    /// 5 is the overwhelming industry default for a star/Likert rating scale;
    /// there is no in-repo quantity this is derived from, unlike
    /// MaxSelections' storage-capacity arithmetic -- recorded here honestly as
    /// a product judgment.
    /// </summary>
    public const int MaxRating = 5;

    /// <summary>
    /// Lower bound. Deliberately 1, not 0 -- see this class's own doc comment
    /// on why a submitted 0 is invalid rather than "unrated".
    /// </summary>
    public const int MinRating = 1;

    private readonly ILocalizer _l;

    public RatingValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Rating;

    /// <summary>
    /// FieldConfigType "slider" -- the natural home for a small, discrete 1-5
    /// scale, and already the value Wave 3.1 Task 10's own probe treated as
    /// Rating's fit (pre-plan analysis R6). SCRIPE-Frontend's generic-form.tsx
    /// FieldConfig["type"] union already carries a "slider" member wired to
    /// the existing, mature Slider component (core/ui/slider.tsx) -- reusing
    /// a real frontend concept, not inventing one. BadgeVariant "info" reused
    /// from Number/Percent -- same plain-numeric-scalar family; badge variants
    /// are not required to be unique.
    ///
    /// HasPlaceholder: FALSE -- verified directly against generic-form.tsx's
    /// own "slider"/"range" branch (the one this FieldConfigType renders
    /// through): it passes the Radix Slider component value/onValueChange/
    /// min/max/step, with no placeholder prop anywhere in that branch, and
    /// core/ui/slider.tsx itself has no placeholder concept at all -- it is a
    /// drag control, not a text input. This is exactly the case
    /// ValueTypeHandlerDescriptorTests' Task 1 rewrite (Wave 3.1) exists to
    /// get right instead of silently defaulting: the old identity-based
    /// formula (`Type is not Boolean/Date`) would have computed true here,
    /// same mistake it made for DateTime.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.rating",
            BadgeVariant: "info",
            HasPlaceholder: false,
            HasOptions: false,
            FieldConfigType: "slider"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// Two checks, in this order: (1) the scalar parses as a decimal at all
    /// (identical shape to <see cref="NumberValueTypeHandler.Validate"/>'s own
    /// first check); (2) the parsed number is a whole number AND falls within
    /// the inclusive <see cref="MinRating"/>-<see cref="MaxRating"/> range.
    /// Both the non-integer case (3.5) and the out-of-range case (0, 6, -1)
    /// fail this SAME second check with the SAME message ("must be a whole
    /// number from 1 to 5") -- deliberately one message, not two: a
    /// fractional 3.5 is precisely as invalid a rating as an out-of-range 6
    /// is, for the same underlying reason (it is not one of the five whole
    /// numbers a rating can be), so a single message describing the actual
    /// legal set is more useful to an API caller than two separately-worded
    /// errors for what is really one constraint.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (!TryToDecimal(scalar!, out var number))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.ratingExpected", new { key = definition.Key }]
            );
        }

        if (number != decimal.Truncate(number) || number < MinRating || number > MaxRating)
        {
            return Error.Validation(
                ErrorCodes.Range,
                _l[
                    "customFields.values.ratingOutOfRange",
                    new
                    {
                        key = definition.Key,
                        min = MinRating,
                        max = MaxRating,
                    }
                ]
            );
        }

        return (object?)number;
    }

    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(null);
        columns.SetValueNumber(validatedScalar as decimal?);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueNumber;

    /// <summary>
    /// Byte-for-byte the same shape as
    /// <see cref="NumberValueTypeHandler"/>'s own private <c>TryToDecimal</c>
    /// (and <see cref="PercentValueTypeHandler"/>'s own copy) -- deliberately
    /// DUPLICATED rather than made shareable; see
    /// <see cref="PercentValueTypeHandler"/>'s identical doc comment on this
    /// method for why (NumberValueTypeHandler.cs sits outside this batch's
    /// file ownership, and a new shared static helper for three callers would
    /// itself be new backend infrastructure this batch's scope rules out).
    /// </summary>
    private static bool TryToDecimal(object scalar, out decimal value)
    {
        switch (scalar)
        {
            case decimal d:
                value = d;
                return true;
            case double db:
                value = (decimal)db;
                return true;
            case int i:
                value = i;
                return true;
            case string s
                when decimal.TryParse(
                    s,
                    NumberStyles.Any,
                    CultureInfo.InvariantCulture,
                    out var parsed
                ):
                value = parsed;
                return true;
            default:
                value = default;
                return false;
        }
    }
}
