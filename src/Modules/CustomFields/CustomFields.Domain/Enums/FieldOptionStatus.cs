namespace CustomFields.Domain.Enums;

/// <summary>
/// Three-state option lifecycle (design spec §4.4), copying the one fully-
/// documented precedent found in the design survey (Salesforce picklist
/// values). Active = offered to new records. Deactivated = invisible to new
/// records, preserved and still rendered on existing ones, reactivatable.
/// Deleted = the option row itself is soft-deleted (Entity.IsDeleted) after
/// an explicit remap-or-blank choice on every value currently referencing
/// it -- that remap workflow is later-wave admin-surface work, not built in
/// this wave.
/// </summary>
public enum FieldOptionStatus
{
    Active = 0,
    Deactivated = 1,
    Deleted = 2,
}
