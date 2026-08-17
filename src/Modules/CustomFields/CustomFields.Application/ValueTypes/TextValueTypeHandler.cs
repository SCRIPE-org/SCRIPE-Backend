using Core.Application.Common;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Ported verbatim from SaveEntityCustomFieldValuesCommandHandler.AssignScalar's
/// Text case and CustomFieldScalarExtractor's Text arm (Wave 2 Step 2.1).
/// </summary>
public sealed class TextValueTypeHandler : IValueTypeHandler
{
    public CustomFieldValueType Type => CustomFieldValueType.Text;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.Text (valueTypeRegistry.ts) exactly.</summary>
    public ValueTypeDescriptor Descriptor => new(
        LabelKey: "customField.valueTypes.text",
        BadgeVariant: "secondary",
        HasPlaceholder: true,
        HasOptions: false,
        FieldConfigType: "text");

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    public Result<object?> Validate(object? scalar, CustomField definition) =>
        scalar?.ToString();

    public void Write(object? validatedScalar, Action<string?> setText, Action<decimal?> setNumber,
        Action<bool?> setBoolean, Action<DateTime?> setDate)
    {
        setText(validatedScalar as string);
        setNumber(null);
        setBoolean(null);
        setDate(null);
    }

    public object? Project(string? text, decimal? number, bool? boolean, DateTime? date) => text;
}
