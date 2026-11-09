using System.Globalization;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.2 Tier B Batch 2 (pre-plan analysis §"Percent", PD-2). Percent is a
/// plain <c>ValueNumber</c> scalar, structured after
/// <see cref="NumberValueTypeHandler"/>'s precedent almost exactly -- the only
/// addition is a 0-100 range check layered on top of the same
/// <see cref="TryToDecimal"/> parse.
///
/// STORAGE (PD-2, locked upstream, not revisited here): stores the number the
/// user typed, 0-100, in <c>ValueNumber</c> -- a user typing 25 stores 25, not
/// 0.25. This keeps storage and display in agreement; the alternative (storing
/// a 0-1 fraction) would make every read path re-derive "what did the tenant
/// actually type" and would silently disagree with export/API responses that
/// echo the stored number back unchanged.
///
/// DECIMALS: ALLOWED, unlike Rating (see RatingValueTypeHandler's contrasting
/// ruling). A percentage of 33.5% is meaningful data (a completion rate, a
/// discount, a score) the same way Number already allows fractional values;
/// there is no product reason to truncate it, and <c>ValueNumber</c>'s
/// <c>HasPrecision(18, 6)</c> already gives six decimal places of headroom
/// with no schema change needed. No additional rounding/truncation is applied
/// here -- the value is persisted exactly as parsed, same as Number's own
/// handler does.
///
/// THE FRONTEND TRAP THIS HANDLER CANNOT FIX, BUT DOCUMENTS (pre-plan §"one
/// trap that belongs to the frontend"): <c>Intl.NumberFormat(locale, { style:
/// "percent" })</c> expects a 0-1 FRACTION and multiplies by 100 internally --
/// naively handing it a stored 25 renders "2500%". Whoever writes
/// <c>formatCustomFieldValue.tsx</c>'s Percent case (Batch 3) must either
/// divide the stored value by 100 before calling that API, or skip
/// <c>Intl.NumberFormat</c>'s percent style entirely and format the plain
/// number with a hand-appended "%". This comment, plus this type's storage
/// convention being spelled out here in the one place both the backend and
/// any future reader of this file will look, is this batch's entire
/// contribution to defending against that trap -- the fix itself is Batch 3's
/// frontend work.
/// </summary>
public sealed class PercentValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public PercentValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Percent;

    /// <summary>
    /// FieldConfigType "number" -- deliberately REUSED from
    /// <see cref="NumberValueTypeHandler"/>'s own Descriptor, not a new
    /// "percent" concept. SCRIPE-Frontend's generic-form.tsx FieldConfig["type"]
    /// union has no "percent" member (verified directly against that file --
    /// the only numeric-shaped members are "number", "slider" and "range"),
    /// and inventing one here would break every prior wave's own rule: reuse a
    /// real frontend concept, never invent one (the precedent LongText/
    /// DateTime/MultiSelect/Email/Url/Phone all followed for "textarea"/
    /// "datetime"/"multi-select"/"email"/"url"/"tel"). Percent's write-mode
    /// surface is honestly just a typed numeric input constrained 0-100 by
    /// this handler's own Validate, the same shape Number already renders
    /// through -- unlike Rating (a small, discrete 1-5 Likert/star scale,
    /// R6's natural fit for the existing Slider component), a percentage's
    /// natural input gesture is typed digits, not a drag. BadgeVariant "info"
    /// reused from Number for the same reason -- same plain-numeric-scalar
    /// family; badge variants are not required to be unique (DateTime reused
    /// Date's "warning", MultiSelect reused Select's "default").
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.percent",
            BadgeVariant: "info",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "number"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    /// <summary>
    /// Two checks, in this order: (1) the scalar parses as a decimal at all
    /// (identical shape to <see cref="NumberValueTypeHandler.Validate"/>'s own
    /// first check); (2) the parsed number falls within the inclusive 0-100
    /// range PD-2 defines. No integer requirement -- see this class's own doc
    /// comment on decimals.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (!TryToDecimal(scalar!, out var number))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.percentExpected", new { key = definition.Key }]
            );
        }

        if (number < MinPercent || number > MaxPercent)
        {
            return Error.Validation(
                ErrorCodes.Range,
                _l[
                    "customFields.values.percentOutOfRange",
                    new
                    {
                        key = definition.Key,
                        min = MinPercent,
                        max = MaxPercent,
                    }
                ]
            );
        }

        return (object?)number;
    }

    private const decimal MinPercent = 0m;
    private const decimal MaxPercent = 100m;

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
    /// -- deliberately DUPLICATED rather than made shareable, since
    /// NumberValueTypeHandler.cs is outside this batch's file ownership (see
    /// this batch's report) and introducing a new shared static helper for
    /// two callers would itself be "new backend infrastructure" this batch's
    /// scope explicitly rules out. Kept identical on purpose so Percent's
    /// decimal-parsing behaviour never silently drifts from Number's.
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
