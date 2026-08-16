using CustomFields.Domain.Enums;

namespace CustomFields.Application.Helpers;

/// <summary>
/// Shared scalar-extraction mapping for both value shapes (CustomFieldValue and
/// EntityFieldValue) -- both store the same four typed columns (ValueText,
/// ValueNumber, ValueBoolean, ValueDate), selected by the owning definition's
/// ValueType, so the switch only needs to exist once. Consolidated here (Step 1.4
/// final-review fix round, Fix 7) out of GetEntityCustomFieldValuesQueryHandler and
/// GetBulkEntityCustomFieldValuesQueryHandler, which previously each carried their
/// own identical private copy of this exact method.
/// </summary>
internal static class CustomFieldScalarExtractor
{
    public static object? ExtractScalar(
        CustomFieldValueType valueType, string? text, decimal? number, bool? boolean, DateTime? date) =>
        valueType switch
        {
            CustomFieldValueType.Text or CustomFieldValueType.Select => text,
            CustomFieldValueType.Number => number,
            CustomFieldValueType.Boolean => boolean,
            CustomFieldValueType.Date => date,
            _ => null,
        };
}
