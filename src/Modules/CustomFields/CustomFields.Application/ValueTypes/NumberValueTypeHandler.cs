using System.Globalization;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Ported verbatim from SaveEntityCustomFieldValuesCommandHandler.AssignScalar's
/// Number case and TryToDecimal (Wave 2 Step 2.1).
/// </summary>
public sealed class NumberValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public NumberValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Number;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.Number (valueTypeRegistry.ts) exactly.</summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.number",
            BadgeVariant: "info",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "number"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (!TryToDecimal(scalar!, out var number))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.numberExpected", new { key = definition.Key }]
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
    }

    public object? Project(ValueColumnReader columns) => columns.ValueNumber;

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
