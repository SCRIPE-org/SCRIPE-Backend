using CustomFields.Domain.Entities;

namespace CustomFields.Application.Abstractions;

/// <summary>
/// Builds the XLSX workbook for a custom-field DEFINITION export — Wave 6 row 6.4.
///
/// DEFINITIONS, NOT VALUES
/// -----------------------
/// What fields exist, of what type, with what configuration. The VALUE export that capability C08
/// describes is a different deliverable and is blocked on prerequisite P-1: Wave 4's exit gate
/// requires that a caller without a target's read permission cannot enumerate a single record
/// through search, resolve, definition creation <i>or export</i>, and there is still nothing to
/// re-run per result. Do not extend this service to emit values without closing that first.
///
/// XLSX ONLY, AND CSV IS NOT AN OVERSIGHT
/// --------------------------------------
/// CSV has no cell-type concept, so a CSV writer cannot mark a cell as text and any CSV path
/// reintroduces the formula-injection problem this service is built to avoid. There is deliberately
/// no CSV overload to add one to.
/// </summary>
public interface ICustomFieldDefinitionExportService
{
    /// <summary>
    /// Renders the given definitions to an XLSX workbook.
    /// </summary>
    /// <param name="definitions">
    /// Already filtered and already authorized. This service applies no security of its own — the
    /// handler resolves the tenant scope and drops restricted fields before calling, because that is
    /// where the caller context lives. Passing an unfiltered set here exports it verbatim.
    /// </param>
    /// <returns>The workbook bytes.</returns>
    byte[] BuildWorkbook(IReadOnlyList<CustomField> definitions);
}
