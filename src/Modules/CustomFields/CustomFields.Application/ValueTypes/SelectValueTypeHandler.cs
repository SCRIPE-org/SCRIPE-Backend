using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Helpers;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Ported verbatim from SaveEntityCustomFieldValuesCommandHandler.AssignScalar's
/// Select case (Wave 2 Step 2.1). Select is the only Step 2.1 type whose Validate
/// reads a second piece of state -- definition.Options -- beyond the scalar itself
/// (D30). Delegates option parsing to the existing
/// CustomFieldOptionsParser.ParseOptions rather than duplicating its body (D33):
/// that parser stays its own file/internal-static shape because 3 other call sites
/// (GetBulkEntityCustomFieldValuesQueryHandler, GetEntityCustomFieldValuesQueryHandler,
/// FieldDefinitionBundleBuilder) still depend on it directly pending their own
/// migration in Tasks 8/9 -- D33's "absorb" is conceptual ownership (Select's option
/// list is this handler's detail), not a code move.
///
/// ValueOptionId resolution (the FieldOption label-match logic against a submitted
/// option, pre-port lines 282-293) is intentionally NOT part of Write here: Write
/// only knows the 4 shared scalar columns, not EntityFieldValue's Select-specific
/// ValueOptionId column. That resolution logic stays in
/// SaveEntityCustomFieldValuesCommandHandler until Task 7's rewire.
/// </summary>
public sealed class SelectValueTypeHandler : IValueTypeHandler
{
    private readonly ILocalizer _l;

    public SelectValueTypeHandler(ILocalizer localizer) => _l = localizer;

    public CustomFieldValueType Type => CustomFieldValueType.Select;

    /// <summary>Mirrors VALUE_TYPE_CATALOG.Select (valueTypeRegistry.ts) exactly.</summary>
    public ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.select",
            BadgeVariant: "default",
            HasPlaceholder: true,
            HasOptions: true,
            FieldConfigType: "select"
        );

    public (object?, bool) Parse(object? raw) => ValueTypeParsing.ExtractScalar(raw);

    public bool IsEmpty(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));

    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        // Trimmed before comparison: stored options are already trimmed by
        // CustomFieldOptionsParser.ParseOptions (TrimEntries), but the submitted
        // value wasn't, so " Medium" failed against a stored "Medium" (design doc
        // W0-4/GAP 2). Comparison stays ordinal (case-sensitive) deliberately:
        // options are literal display strings the tenant controls, and two options
        // differing only by case ("Medium"/"medium") are a legitimate distinct pair
        // -- silently folding case here would make them collide.
        var text = scalar?.ToString()?.Trim();
        var allowed = CustomFieldOptionsParser.ParseOptions(definition.Options);
        if (!allowed.Contains(text, StringComparer.Ordinal))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l[
                    "customFields.values.selectInvalidOption",
                    new { value = text, key = definition.Key }
                ]
            );
        }

        return (object?)text;
    }

    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        columns.SetValueText(validatedScalar as string);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
    }

    public object? Project(ValueColumnReader columns) => columns.ValueText;
}
