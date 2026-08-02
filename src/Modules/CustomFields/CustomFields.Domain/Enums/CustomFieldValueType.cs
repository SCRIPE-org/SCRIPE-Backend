namespace CustomFields.Domain.Enums;

/// <summary>
/// How a custom field's stored string value is interpreted and validated.
/// Values are persisted as strings and parsed per this type, avoiding an
/// untyped MetadataJson blob (AGENTS.md §7.3 / forbidden designs).
/// </summary>
public enum CustomFieldValueType
{
    Text = 0,
    Number = 1,
    Boolean = 2,
    Date = 3,
    Select = 4,
}
