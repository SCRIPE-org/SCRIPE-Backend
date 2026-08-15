namespace CustomFields.Domain.Enums;

/// <summary>
/// How a custom field's stored value is interpreted. Values are persisted in
/// typed columns on CustomFieldValue (one populated per row, selected by this
/// enum), not as an untyped JSON blob -- see
/// reports/SCRIPE_CustomFields_Platform_Capability_Design_2026-08-10.md §4 (D1).
/// </summary>
public enum CustomFieldValueType
{
    Text = 0,
    Number = 1,
    Boolean = 2,
    Date = 3,
    Select = 4,
}
