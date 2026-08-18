namespace CustomFields.Domain.Enums;

/// <summary>
/// How a custom field's stored value is interpreted. Values are persisted in
/// typed columns on CustomFieldValue (one populated per row, selected by this
/// enum), not as an untyped JSON blob -- see
/// reports/SCRIPE_CustomFields_Platform_Capability_Design_2026-08-10.md §4 (D1).
///
/// Members are assigned EXPLICIT integer values because they are persisted as
/// plain `integer` columns (no DDL, see the Wave 3.1 migration's item 5) --
/// the underlying int is durable data, not just an in-memory ordinal, so a
/// member's number must never be reassigned or reused once shipped. New
/// members always take the next free value; nothing already shipped is
/// renumbered. LongText = 5 is Wave 3.1 Task 5's addition (ruling R8);
/// DateTime = 6 is Task 7's addition (ruling R7) -- a UTC instant
/// (ValueDate) plus a per-value IANA zone id (ValueTimeZoneId). "Date as a
/// true calendar date" (Task 6) reused the existing Date = 3 member rather
/// than minting a new one -- see DateValueTypeHandler. MultiSelect = 7 is
/// Task 8's addition (ruling R5/R9) -- the first ONE-TO-MANY value type: the
/// parent EntityFieldValue row stays exactly one per (owner, definition) per
/// R2, with multiplicity carried entirely by child rows in the new
/// EntityFieldValueOption table (Task 3). ValueText on both tables carries
/// the selected options' labels, newline-delimited, as the dual-write parity
/// carrier and D12 label fallback -- see MultiSelectValueTypeHandler.
/// </summary>
public enum CustomFieldValueType
{
    Text = 0,
    Number = 1,
    Boolean = 2,
    Date = 3,
    Select = 4,
    LongText = 5,
    DateTime = 6,
    MultiSelect = 7,
}
