using System.Globalization;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.3 Backend Task B (pre-plan analysis ruling R4). Duration is a plain
/// <c>ValueNumber</c> scalar, structured after <see cref="NumberValueTypeHandler"/>'s
/// precedent almost exactly -- the same "layer a range check on the same
/// TryToDecimal parse" shape Percent/Rating/Currency's own amount all use.
///
/// UNIT (R4 -- stated explicitly here, because a bare number has no unit of
/// its own and that ambiguity is exactly what made Percent's 0-100 decision
/// necessary): MINUTES. NOT seconds, NOT an ISO 8601 duration string. The
/// design spec (Value_Type_System_Design.md §4.3) says "ISO 8601 duration /
/// seconds", but no ISO 8601 duration parser exists anywhere in this backend
/// (exhaustive grep for <c>XmlConvert.ToTimeSpan</c> and duration-pattern
/// tokens returns zero hits -- building one would be new, unprecedented
/// work). This codebase's own REPEATED convention for duration-shaped data is
/// minutes, in two unrelated modules, both in the exact booking/scheduling
/// domain the spec itself cites as Duration's motivating use case:
/// <c>Venue.Domain.Entities.OperatingPolicy.SetupBufferMinutes</c>/
/// <c>CleanupBufferMinutes</c>, and
/// <c>CatalogPricing.Domain.Entities.ResourceRentalOffering.MinDurationMinutes</c>/
/// <c>MaxDurationMinutes</c>/<c>IncrementMinutes</c>. Minutes wins on
/// in-repo precedent, not on the spec's literal wording.
///
/// PRECISION: <c>decimal</c> (<c>ValueNumber</c> is already
/// <c>decimal(18,6)</c>), so sub-minute precision is available where a
/// tenant needs it -- 1.5 means 90 seconds -- without forcing every caller to
/// think in seconds. No rounding/truncation is applied here; the value is
/// persisted exactly as parsed, same as <see cref="NumberValueTypeHandler"/>'s
/// own handler.
///
/// VALIDATION: negatives are rejected (a duration cannot be less than zero
/// minutes); zero itself IS accepted (a zero-minute buffer/duration is a
/// legitimate value -- e.g. "no setup buffer", mirroring
/// <c>OperatingPolicy.SetupBufferMinutes</c>' own "0 = none" convention). No
/// upper bound is enforced -- R4 asks only that negatives be rejected, and
/// unlike MultiSelect's <c>MaxSelections</c> or Rating's <c>MaxRating</c>
/// (both a derivable/product-judged ceiling), there is no in-repo quantity to
/// derive one from here; inventing one would be scope creep beyond what R4
/// actually rules.
/// </summary>
public sealed class DurationValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public DurationValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Duration;

    /// <summary>
    /// FieldConfigType "number" -- deliberately REUSED from
    /// <see cref="NumberValueTypeHandler"/>'s own Descriptor (same "reuse a
    /// real frontend concept, don't invent one" precedent Percent's and
    /// Currency's own doc comments already follow), NOT a new "duration"
    /// concept: SCRIPE-Frontend's generic-form.tsx FieldConfig["type"] union
    /// has no "duration" member, and a plain typed numeric input (minutes) is
    /// an honest fit for what this handler actually validates -- there is no
    /// discrete/drag-control shape here the way Rating's 1-5 scale earned
    /// "slider". HasPlaceholder: true, same reason Number/Percent/Currency
    /// all have it -- a typed numeric input. BadgeVariant "info" reused from
    /// Number/Percent/Rating/Currency -- same plain-numeric-scalar family;
    /// badge variants are not required to be unique.
    /// </summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.duration",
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
    /// first check); (2) the parsed number of minutes is not negative. No
    /// upper bound -- see this class's own doc comment on why R4 does not ask
    /// for one.
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (!TryToDecimal(scalar!, out var minutes))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.durationExpected", new { key = definition.Key }]
            );
        }

        if (minutes < MinDurationMinutes)
        {
            return Error.Validation(
                ErrorCodes.Range,
                _l["customFields.values.durationNegative", new { key = definition.Key }]
            );
        }

        return (object?)minutes;
    }

    private const decimal MinDurationMinutes = 0m;

    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(null);
        columns.SetValueNumber(validatedScalar as decimal?);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
        columns.SetValueCurrencyCode(null);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueNumber;

    /// <summary>
    /// Byte-for-byte the same shape as <see cref="NumberValueTypeHandler"/>'s
    /// own private <c>TryToDecimal</c> (and Percent/Rating/Currency's own
    /// copies) -- deliberately DUPLICATED rather than made shareable, same
    /// reasoning each of those handlers' own doc comments give:
    /// NumberValueTypeHandler.cs sits outside this task's file ownership, and
    /// a new shared static helper for five callers would itself be new
    /// backend infrastructure outside this task's scope.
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
