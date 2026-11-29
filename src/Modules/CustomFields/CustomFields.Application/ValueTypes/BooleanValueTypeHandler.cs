using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Ported verbatim from SaveEntityCustomFieldValuesCommandHandler.AssignScalar's
/// Boolean case and TryToBoolean (Wave 2 Step 2.1).
/// </summary>
public sealed class BooleanValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public BooleanValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Boolean;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.Boolean (valueTypeRegistry.ts) exactly.</summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.boolean",
            BadgeVariant: "success",
            HasPlaceholder: false,
            HasOptions: false,
            FieldConfigType: "switch"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        if (!TryToBoolean(scalar!, out var boolean))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.booleanExpected", new { key = definition.Key }]
            );
        }

        return (object?)boolean;
    }

    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(null);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(validatedScalar as bool?);
        columns.SetValueDate(null);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueBoolean;

    private static bool TryToBoolean(object scalar, out bool value)
    {
        switch (scalar)
        {
            case bool b:
                value = b;
                return true;
            case string s when bool.TryParse(s, out var parsed):
                value = parsed;
                return true;
            default:
                value = default;
                return false;
        }
    }
}
