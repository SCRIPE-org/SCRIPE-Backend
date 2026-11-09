using ClosedXML.Excel;
using CustomFields.Application.Abstractions;

namespace CustomFields.Infrastructure.Services;

/// <summary>
/// XLSX writer for the custom-field VALUE export — Wave 6 row 6.4's completion. Sibling of
/// <see cref="CustomFieldDefinitionExportService"/>, and deliberately a SEPARATE class rather than an
/// overload folded into it: the two write different row shapes from different sources
/// (<c>CustomField</c> definitions there, synthesized <see cref="CustomFieldValueExportRow"/>s here),
/// and every column here is a plain pre-formatted string handed in by the handler rather than a typed
/// domain property this writer would format itself. Sharing one class would mean one of the two either
/// grew a second unrelated <c>BuildWorkbook</c> overload or started accepting a row shape it does not
/// own.
///
/// <para>
/// FORMULA INJECTION: the identical defence as <see cref="CustomFieldDefinitionExportService"/>, and
/// arguably more load-bearing here — every string in this workbook is either admin-authored (the field
/// key/labels) or END-USER-authored (the stored value itself, and the record's own display name, which
/// several owner entity types build from user-editable name fields). <c>FormulaA1</c> is never used;
/// every cell goes through <see cref="SetText"/>, which sets the value and then asserts the cell is
/// typed as text and carries no formula. See that class's own doc comment for why there is no
/// <c>'</c>-prefix escaper either — the reasoning is unchanged by the row shape.
/// </para>
/// </summary>
public sealed class CustomFieldValueExportService : ICustomFieldValueExportService
{
    private const string SheetName = "Custom field values";

    /// <summary>
    /// Column headers, in order — the column order, with no second list to keep in step. Long format:
    /// one row per (owner record, field), so every field's identity travels on the row rather than
    /// becoming a column.
    /// </summary>
    public static readonly string[] Headers =
    [
        "Entity type",
        "Record",
        "Record ID",
        "Field key",
        "Field ID",
        "Label (EN)",
        "Label (AR)",
        "Value type",
        "Sensitivity",
        "Value",
    ];

    public byte[] BuildWorkbook(IReadOnlyList<CustomFieldValueExportRow> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SheetName);

        for (var i = 0; i < Headers.Length; i++)
        {
            // Our own literals, not user input -- but routed through the same helper as everything
            // else so a future contributor copying a nearby line lands on the safe one.
            SetText(sheet.Cell(1, i + 1), Headers[i]);
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);

        var row = 2;
        foreach (var r in rows)
        {
            var column = 1;

            SetText(sheet.Cell(row, column++), r.EntityTypeKey);
            SetText(sheet.Cell(row, column++), r.RecordLabel);
            SetText(sheet.Cell(row, column++), r.RecordId);
            SetText(sheet.Cell(row, column++), r.FieldKey);
            SetText(sheet.Cell(row, column++), r.FieldId);
            SetText(sheet.Cell(row, column++), r.LabelEn);
            SetText(sheet.Cell(row, column++), r.LabelAr);
            SetText(sheet.Cell(row, column++), r.ValueType);
            SetText(sheet.Cell(row, column++), r.Sensitivity);
            SetText(sheet.Cell(row, column), r.Value);

            row++;
        }

        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// Writes a value as TEXT and proves it — byte-for-byte the same helper and the same reasoning as
    /// <see cref="CustomFieldDefinitionExportService"/>'s own <c>SetText</c>. Duplicated rather than
    /// shared: the two writers are already independently documented and independently tested siblings,
    /// and a shared static helper would create a dependency between two classes whose only real
    /// relationship is "both write inert XLSX text" — the one line worth sharing is far cheaper to
    /// duplicate than to couple.
    /// </summary>
    private static void SetText(IXLCell cell, string? value)
    {
        cell.Value = value ?? string.Empty;

        if (cell.HasFormula)
        {
            throw new InvalidOperationException(
                $"Export cell {cell.Address} carries a formula. Every user-derived cell in this "
                    + "workbook must be inert text; see CustomFieldValueExportService's own doc comment "
                    + "before changing how cells are written."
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
}
