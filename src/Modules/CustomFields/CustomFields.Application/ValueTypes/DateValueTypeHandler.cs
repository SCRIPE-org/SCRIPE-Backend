using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using System.Globalization;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Ported verbatim from SaveEntityCustomFieldValuesCommandHandler.AssignScalar's
/// Date case and TryToDate (Wave 2 Step 2.1). The DateTime.SpecifyKind step is not
/// redundant with TryToDate's AdjustToUniversal/AssumeUniversal parse flags -- those
/// affect how an offset-bearing string parses; SpecifyKind stamps Kind afterward for
/// the (common) case of a date-only string with no offset.
/// </summary>
public sealed class DateValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public DateValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Date;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.Date (valueTypeRegistry.ts) exactly.</summary>
    public ValueTypeDescriptor Descriptor => new(
        LabelKey: "customField.valueTypes.date",
        BadgeVariant: "warning",
        HasPlaceholder: false,
        HasOptions: false,
        FieldConfigType: "date");

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (!TryToDate(scalar!, out var date))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.dateExpected", new { key = definition.Key }]);
        }

        return (object?)DateTime.SpecifyKind(date, DateTimeKind.Utc);
    }

    public void Write(object? validatedScalar, Action<string?> setText, Action<decimal?> setNumber,
        Action<bool?> setBoolean, Action<DateTime?> setDate)
    {
        setText(null);
        setNumber(null);
        setBoolean(null);
        setDate(validatedScalar as DateTime?);
    }

    public object? Project(string? text, decimal? number, bool? boolean, DateTime? date) => date;

    private static bool TryToDate(object scalar, out DateTime value)
    {
        switch (scalar)
        {
            case DateTime dt: value = dt; return true;
            case string s when DateTime.TryParse(
                s, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed):
                value = parsed; return true;
            default: value = default; return false;
        }
    }
}
