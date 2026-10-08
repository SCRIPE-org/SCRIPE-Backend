namespace CustomFields.Application.Abstractions;

/// <summary>
/// Builds the XLSX workbook for a custom-field VALUE export â€” Wave 6 row 6.4's completion. The
/// definitions sibling is <see cref="ICustomFieldDefinitionExportService"/>.
///
/// <para>
/// XLSX ONLY, for the identical reason as the definitions writer: CSV has no cell-type concept, so it
/// cannot mark a cell as text, and a CSV path would reintroduce the formula-injection problem this
/// service exists to avoid.
/// </para>
/// </summary>
public interface ICustomFieldValueExportService
{
    /// <summary>
    /// Renders the given rows to an XLSX workbook.
    /// </summary>
    /// <param name="rows">
    /// Already filtered, already authorized, and already formatted to plain strings. This service
    /// applies no security and no scalar-formatting logic of its own â€” the handler resolves the
    /// caller's accessible owner records, drops restricted fields, and turns each field's typed
    /// scalar into display text (through the same <c>IValueTypeHandlerRegistry.Project</c> every read
    /// endpoint uses) before a row ever reaches here. That split exists because there is no single
    /// stable domain entity for "(owner record, field, value)" the way <c>CustomField</c> is for a
    /// definition â€” this row shape is synthesized per export, so pushing typed <c>object?</c> scalars
    /// across the Application/Infrastructure boundary would leak a value-type decision (how to render
    /// a <c>decimal</c> vs a multi-select list vs a reference) into a layer that should only know how
    /// to write inert spreadsheet text.
    /// </param>
    /// <returns>The workbook bytes.</returns>
    byte[] BuildWorkbook(IReadOnlyList<CustomFieldValueExportRow> rows);
}

/// <summary>
/// One (owner record, field) row of a value export â€” every field already rendered as plain,
/// formula-safe display text by the handler. See <see cref="ICustomFieldValueExportService"/> for why
/// nothing here is a typed scalar.
/// </summary>
/// <param name="EntityTypeKey">The owner entity type, e.g. "hrms.staff-member". Constant across a whole export.</param>
/// <param name="RecordLabel">
/// The owner record's own display name, exactly as <c>IEntityLookupProvider</c> projects it for a
/// picker â€” never a raw internal field concatenation, so this label agrees with what the caller sees
/// everywhere else that record is referenced.
/// </param>
/// <param name="RecordId">The owner record's id, ENCRYPTED â€” never a raw <c>Guid</c>, matching every id that crosses the API boundary.</param>
/// <param name="FieldKey">The custom field's stable key.</param>
/// <param name="FieldId">The field definition's id, encrypted.</param>
/// <param name="LabelEn">The field's English label.</param>
/// <param name="LabelAr">The field's Arabic label, or null when none is set.</param>
/// <param name="ValueType">The field's <c>CustomFieldValueType</c>, as text â€” tells a reader how to interpret <see cref="Value"/>.</param>
/// <param name="Sensitivity">The field's <c>FieldSensitivity</c>, as text â€” reported, same as the definitions export, so a sensitive value is flagged rather than left to guesswork.</param>
/// <param name="Value">
/// The stored value's display text, or empty when the owner has no value stored for this field. Never
/// null â€” a blank text cell, not a blank (typeless) one; see the writer for why that distinction
/// matters to the formula-injection defence.
/// </param>
/// <summary>
/// Represents the CustomFieldValueExportRow type.
/// </summary>
public sealed record CustomFieldValueExportRow(
    string EntityTypeKey,
    string RecordLabel,
    string RecordId,
    string FieldKey,
    string FieldId,
    string LabelEn,
    string? LabelAr,
    string ValueType,
    string Sensitivity,
    string Value);
