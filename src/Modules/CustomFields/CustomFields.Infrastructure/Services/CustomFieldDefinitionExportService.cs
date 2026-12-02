using ClosedXML.Excel;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Infrastructure.Services;

/// <summary>
/// XLSX writer for the custom-field definition export — Wave 6 row 6.4.
///
/// FORMULA INJECTION: FOUR MEASURES, AND ONE DELIBERATE NON-MEASURE
/// ---------------------------------------------------------------
/// Every string in this workbook is admin-authored free text — labels, placeholders, option lists.
/// Opened in Excel, a cell beginning <c>=</c>, <c>+</c>, <c>-</c> or <c>@</c> can be interpreted as a
/// formula, and a formula can exfiltrate data or launch a process. There was <b>zero</b> defence
/// anywhere in this product when this was written, and the docs claimed one that did not exist.
///
/// <list type="number">
/// <item>
/// <b><c>FormulaA1</c> is never used in this file.</b> It is the only mechanism that can turn stored
/// text into a live formula: ClosedXML's own documentation states that setting <c>Value</c> clears
/// any formula, so the value setter cannot create one. A definition export needs no formulas at all.
/// </item>
/// <item>
/// <b>Every user-derived cell goes through <see cref="SetText"/>,</b> which sets the value and then
/// ASSERTS the cell is typed as text and carries no formula. Text typing is already ClosedXML's
/// behaviour for a string; what was missing is anything that says so and fails if it stops being
/// true.
/// </item>
/// <item>
/// <b>No <c>'</c>-prefix escaper.</b> That is the wrong control for XLSX and worth naming so nobody
/// adds one: it mutates the exported value, Excel re-activates neutralised formulas on
/// save-and-reopen, and it is defeated by a payload that crosses a field separator. ClosedXML's
/// native <c>IncludeQuotePrefix</c> style is the correct tool if a visual guard is ever wanted, and
/// it does not alter the stored value.
/// </item>
/// <item>
/// <b>Tests assert the payloads directly</b> — <c>=1+1</c>, <c>@SUM(A1)</c>,
/// <c>+cmd|' /c calc'!A1</c> — each round-tripping byte-identically with <c>HasFormula == false</c>.
/// </item>
/// </list>
///
/// BUFFERED, NOT STREAMED, AND THAT IS NOT LAZINESS
/// -----------------------------------------------
/// ClosedXML assembles the entire OPC package before it can emit anything; <c>SaveAs(Stream)</c> is
/// not incremental. So true streaming is not available at any price, and a definition export is tens
/// to hundreds of rows regardless. The handler caps the row count rather than relying on that.
///
/// The <c>byte[]</c> here costs one extra copy over handing back the <c>MemoryStream</c> — that is the
/// price of returning the shared <c>ExportResult</c> record every other exporter in the product uses,
/// and at this size it is not worth a second contract.
/// </summary>
public sealed class CustomFieldDefinitionExportService : ICustomFieldDefinitionExportService
{
    private const string SheetName = "Custom field definitions";

    /// <summary>
    /// Column headers, in order. The order is the column order — there is no second list to keep in
    /// step, and a test pins these names so a reordering that would silently shift a column's meaning
    /// fails loudly.
    /// </summary>
    public static readonly string[] Headers =
    [
        "Entity type",
        "Key",
        "Label (EN)",
        "Label (AR)",
        "Value type",
        "Required",
        "Active",
        "Sort order",
        "Options (EN)",
        "Options (AR)",
        "Sensitivity",
        "Included in exports",
        "Validator",
        "Validator parameter",
        "Placeholder (EN)",
        "Placeholder (AR)",
        "Scope",
        "Created (UTC)",
    ];

    public byte[] BuildWorkbook(IReadOnlyList<CustomField> definitions)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SheetName);

        for (var i = 0; i < Headers.Length; i++)
        {
            // Headers are OUR literals, not user input, so they need no text assertion -- but they go
            // through the same helper anyway. A future contributor copying a nearby line should land
            // on the safe one.
            SetText(sheet.Cell(1, i + 1), Headers[i]);
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);

        var row = 2;
        foreach (var definition in definitions)
        {
            var column = 1;

            SetText(sheet.Cell(row, column++), definition.EntityTypeKey);
            SetText(sheet.Cell(row, column++), definition.Key);
            SetText(sheet.Cell(row, column++), definition.LabelEn);
            SetText(sheet.Cell(row, column++), definition.LabelAr);
            SetText(sheet.Cell(row, column++), definition.ValueType.ToString());
            SetText(sheet.Cell(row, column++), Bool(definition.IsRequired));
            SetText(sheet.Cell(row, column++), Bool(definition.IsActive));

            // The one genuinely numeric column. Written as a number so a spreadsheet can sort it,
            // and safe because an int cannot carry a formula.
            sheet.Cell(row, column++).Value = definition.SortOrder;

            SetText(sheet.Cell(row, column++), definition.Options);
            SetText(sheet.Cell(row, column++), definition.OptionsAr);
            SetText(sheet.Cell(row, column++), definition.Sensitivity.ToString());
            // Reported, never used as a filter -- see the handler for why a non-exportable field's
            // DEFINITION still appears here.
            SetText(sheet.Cell(row, column++), Bool(definition.IsExportable));
            SetText(sheet.Cell(row, column++), definition.ValidatorKind?.ToString());
            SetText(sheet.Cell(row, column++), definition.ValidatorParam);
            SetText(sheet.Cell(row, column++), definition.PlaceholderEn);
            SetText(sheet.Cell(row, column++), definition.PlaceholderAr);
            // "Platform" vs "Organisation" rather than a tenant id: an id is not human-useful in a
            // spreadsheet, and resolving a tenant NAME would need a cross-module lookup this module
            // does not have.
            SetText(
                sheet.Cell(row, column++),
                definition.TenantId is null ? "Platform" : "Organisation"
            );
            SetText(sheet.Cell(row, column), definition.CreatedAt.ToString("u"));

            row++;
        }

        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// Writes a value as TEXT and proves it.
    ///
    /// <para>
    /// The assertion is the point. ClosedXML already types a string as text, so on the happy path
    /// this is a no-op — but nothing previously stated the invariant, and nothing stopped a
    /// contributor swapping in <c>FormulaA1</c> or a typed setter. An export that silently starts
    /// emitting live formulas is not a failure anyone would notice until it was exploited, so it
    /// fails here instead, loudly, in one place.
    /// </para>
    ///
    /// <para>
    /// <b>Its removal is deliberately NOT independently observable, and that is not a reason to
    /// delete it.</b> Mutation-tested: replacing the value setter with <c>FormulaA1</c> is caught,
    /// but deleting these two throws while leaving the setter alone changes nothing a test can see —
    /// because the tests re-open the workbook and would catch a formula anyway. The assertion's value
    /// is WHERE and WHEN it fails: at write time, naming the cell, instead of producing a
    /// well-formed file that happens to be dangerous. Recorded here so the next person to run a
    /// mutation sweep classifies this survivor as inert rather than as dead code.
    /// </para>
    /// </summary>
    private static void SetText(IXLCell cell, string? value)
    {
        // Null and empty both become an empty text cell rather than a blank one. A blank cell has no
        // data type at all, which would make the assertion below meaningless for every optional
        // column -- and most columns here are optional.
        // The Value setter, not FormulaA1 and not a typed setter. ClosedXML documents that setting
        // Value CLEARS any formula on the cell -- which is why this is the safe assignment -- and a
        // string assigns as text. The assertions below verify both rather than trusting the doc.
        cell.Value = value ?? string.Empty;

        if (cell.HasFormula)
        {
            throw new InvalidOperationException(
                $"Export cell {cell.Address} carries a formula. Every user-derived cell in this "
                    + "workbook must be inert text; see CustomFieldDefinitionExportService's own doc "
                    + "comment before changing how cells are written."
            );
        }

        if (cell.DataType != XLDataType.Text)
        {
            throw new InvalidOperationException(
                $"Export cell {cell.Address} is typed {cell.DataType}, not Text. A non-text cell can "
                    + "be re-interpreted by a spreadsheet application, which is the whole hazard this "
                    + "export defends against."
            );
        }
    }

    /// <summary>
    /// Booleans as words, not TRUE/FALSE.
    ///
    /// <para>
    /// A real boolean cell is not a text cell, so it would fail the assertion above — and more
    /// usefully, "Yes"/"No" survives a locale change, whereas Excel renders a boolean using the
    /// viewer's own locale and a re-import would then have to guess.
    /// </para>
    /// </summary>
    private static string Bool(bool value) => value ? "Yes" : "No";
}
