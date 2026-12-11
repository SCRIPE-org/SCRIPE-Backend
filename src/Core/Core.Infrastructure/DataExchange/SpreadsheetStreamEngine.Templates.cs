using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Core.Application.DataExchange;
using Core.Infrastructure.Documents;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Core.Infrastructure.DataExchange;

public sealed partial class SpreadsheetStreamEngine
{
    public async Task WriteMultiTabTemplateAsync(
        Stream output,
        SpreadsheetFormat format,
        IReadOnlyList<MultiTabTemplateSheetSpec> sheets,
        string locale = "en",
        CancellationToken ct = default
    )
    {
        if (sheets.Count == 0)
        {
            throw new InvalidOperationException("At least one sheet specification is required.");
        }

        var isAr = locale.StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        if (format is SpreadsheetFormat.Csv or SpreadsheetFormat.Tsv)
        {
            var first = sheets[0];
            var importCols = GetImportableTemplateColumns(first.Descriptor);
            var delimiter = format == SpreadsheetFormat.Tsv ? "\t" : ",";
            var headers = importCols.Select(c => c.Key).ToList();
            var sampleRow = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var col in importCols)
            {
                sampleRow[col.Key] = isAr
                    ? (col.SampleValueAr ?? col.SampleValueEn)
                    : col.SampleValueEn;
            }

            var bytes = await ScripeCsvWriter.WriteBytesAsync(
                delimiter,
                headers,
                headers,
                [sampleRow],
                ct: ct
            );
            await output.WriteAsync(bytes, ct);
            return;
        }

        using var wb = new XLWorkbook();

        foreach (var spec in sheets)
        {
            ct.ThrowIfCancellationRequested();
            var safeSheetName = SanitizeWorksheetName(spec.SheetName);
            var ws = wb.Worksheets.Add(safeSheetName);
            ws.RightToLeft = isAr;

            var importCols = GetImportableTemplateColumns(spec.Descriptor);
            for (var i = 0; i < importCols.Count; i++)
            {
                var col = importCols[i];
                var excelCol = i + 1;

                // Format whole column strictly as @ Text so phones/leading-zeros never turn into scientific notation
                ws.Column(excelCol).Style.NumberFormat.Format = "@";
                ws.Column(excelCol).Width = 24;

                var headerCell = ws.Cell(1, excelCol);
                headerCell.Value = col.Key;
                headerCell.Style.Font.Bold = true;
                headerCell.Style.Fill.BackgroundColor = col.IsRequired
                    ? XLColor.FromHtml("#ECFDF5")
                    : XLColor.FromHtml("#F8FAFC");
                headerCell.Style.Font.FontColor = XLColor.FromHtml("#0B0D10");
                headerCell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

                var sampleCell = ws.Cell(2, excelCol);
                var sampleText = isAr
                    ? (col.SampleValueAr ?? col.SampleValueEn)
                    : col.SampleValueEn;
                sampleCell.Value = CsvFormulaGuard.Neutralize(sampleText);

                if (
                    col.AllowedValues is { Count: > 0 }
                    && string.Join(",", col.AllowedValues).Length <= 240
                )
                {
                    var range = ws.Range(2, excelCol, 5000, excelCol);
                    var dv = range.CreateDataValidation();
                    dv.List($"\"{string.Join(",", col.AllowedValues)}\"", true);
                    dv.IgnoreBlanks = !col.IsRequired;
                    dv.InCellDropdown = true;
                }
                else if (col.DataType == DataExchangeColumnType.Bool)
                {
                    var range = ws.Range(2, excelCol, 5000, excelCol);
                    var dv = range.CreateDataValidation();
                    dv.List("\"true,false\"", true);
                    dv.IgnoreBlanks = !col.IsRequired;
                    dv.InCellDropdown = true;
                }
            }

            ws.SheetView.FreezeRows(1);
        }

        // Bilingual Field Guide Tab
        var guide = wb.Worksheets.Add("Field Guide");
        guide.RightToLeft = isAr;
        string[] guideHeaders =
        [
            "Entity / Sheet",
            "Column Key",
            "Display (EN)",
            "Display (AR)",
            "Type",
            "Required",
            "Allowed / Lookup Values",
            "Description (EN)",
            "Description (AR)",
        ];
        for (var c = 0; c < guideHeaders.Length; c++)
        {
            var cell = guide.Cell(1, c + 1);
            cell.Value = guideHeaders[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B0D10");
            cell.Style.Font.FontColor = XLColor.White;
        }

        var gRow = 2;
        foreach (var spec in sheets)
        {
            foreach (var col in GetImportableTemplateColumns(spec.Descriptor))
            {
                guide.Cell(gRow, 1).Value = CsvFormulaGuard.Neutralize(spec.SheetName);
                guide.Cell(gRow, 2).Value = CsvFormulaGuard.Neutralize(col.Key);
                guide.Cell(gRow, 3).Value = CsvFormulaGuard.Neutralize(col.DisplayNameEn);
                guide.Cell(gRow, 4).Value = CsvFormulaGuard.Neutralize(col.DisplayNameAr);
                guide.Cell(gRow, 5).Value = CsvFormulaGuard.Neutralize(col.DataType.ToString());
                guide.Cell(gRow, 6).Value = col.IsRequired ? "REQUIRED" : "OPTIONAL";
                var allowedOrLookup = col.AllowedValues is { Count: > 0 }
                    ? string.Join(" | ", col.AllowedValues)
                    : col.LookupEntityKey ?? string.Empty;
                guide.Cell(gRow, 7).Value = CsvFormulaGuard.Neutralize(allowedOrLookup);
                guide.Cell(gRow, 8).Value = CsvFormulaGuard.Neutralize(col.DescriptionEn);
                guide.Cell(gRow, 9).Value = CsvFormulaGuard.Neutralize(col.DescriptionAr);
                gRow++;
            }
        }
        guide.Columns().AdjustToContents(1, Math.Max(2, gRow), 10, 48);

        // Hidden _scripe_meta sheet for automated schema matching on re-upload
        var meta = wb.Worksheets.Add("_scripe_meta");
        meta.Visibility = XLWorksheetVisibility.VeryHidden;
        meta.Cell(1, 1).Value = "SheetName";
        meta.Cell(1, 2).Value = "EntityKey";
        meta.Cell(1, 3).Value = "SchemaVersion";
        meta.Cell(1, 4).Value = "SchemaFingerprint";
        meta.Cell(1, 5).Value = "HeaderRowIndex";
        meta.Cell(1, 6).Value = "ColumnKeyMap";
        var mRow = 2;
        foreach (var spec in sheets)
        {
            var safeSheetName = SanitizeWorksheetName(spec.SheetName);
            var fingerprint = !string.IsNullOrWhiteSpace(spec.SchemaFingerprint)
                ? spec.SchemaFingerprint.Trim()
                : ComputeSchemaFingerprint(spec.Descriptor.Columns);
            meta.Cell(mRow, 1).Value = safeSheetName;
            meta.Cell(mRow, 2).Value = spec.EntityKey;
            meta.Cell(mRow, 3).Value = "2.0";
            meta.Cell(mRow, 4).Value = fingerprint;
            meta.Cell(mRow, 5).Value = "1";
            meta.Cell(mRow, 6).Value = "{}";
            mRow++;
        }

        wb.SaveAs(output);
    }

    /// <summary>
    /// Streams rejected import rows using O(1) OpenXML SAX streaming so 50,000+ rejected rows
    /// never allocate a DOM workbook in memory, highlighting diagnostic error columns in Nexus Destructive tints.
    /// </summary>
    public Task WriteRejectedWorkbookAsync(
        Stream output,
        IReadOnlyList<RejectedWorkbookSheetSpec> sheets,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(sheets);

        using var doc = SpreadsheetDocument.Create(
            output,
            SpreadsheetDocumentType.Workbook,
            autoSave: true
        );
        var wbPart = doc.AddWorkbookPart();
        wbPart.Workbook = new Workbook();

        var stylesPart = wbPart.AddNewPart<WorkbookStylesPart>();
        stylesPart.Stylesheet = CreateNexusStylesheet();
        stylesPart.Stylesheet.Save();

        var wbSheets = wbPart.Workbook.AppendChild(new Sheets());
        uint sheetId = 1;

        string[] diagHeaders =
        [
            "_RowNumber",
            "_ErrorCode",
            "_ErrorColumn",
            "_ErrorMessage",
            "_CascadeParentRef",
        ];

        foreach (var spec in sheets)
        {
            ct.ThrowIfCancellationRequested();

            var cleanOrigHeaders = spec
                .Headers.Where(h => !SpreadsheetValueNormalizer.IsDiagnosticHeader(h))
                .Where(h => !DataExchangeInternalKeys.IsInternalKey(h))
                .ToList();

            var allHeaders = cleanOrigHeaders.Concat(diagHeaders).ToList();
            var widths = new List<double>(allHeaders.Count);
            for (var c = 0; c < allHeaders.Count; c++)
            {
                widths.Add(
                    c >= cleanOrigHeaders.Count
                        ? 26.0
                        : Math.Clamp(allHeaders[c].Length + 6.0, 18.0, 42.0)
                );
            }

            var wsPart = wbPart.AddNewPart<WorksheetPart>();
            wbSheets.AppendChild(
                new Sheet
                {
                    Id = wbPart.GetIdOfPart(wsPart),
                    SheetId = sheetId++,
                    Name = SanitizeWorksheetName(spec.SheetName),
                }
            );

            using var writer = OpenXmlWriter.Create(wsPart);
            writer.WriteStartElement(new Worksheet());
            WriteSheetViews(writer, isRtl: false, freezeFirstRow: true);
            WriteColumnsDefinition(writer, widths);
            writer.WriteStartElement(new SheetData());

            // Row 1: Headers
            writer.WriteStartElement(new Row { RowIndex = 1 });
            for (var c = 0; c < allHeaders.Count; c++)
            {
                var colNum = c + 1;
                if (c >= cleanOrigHeaders.Count)
                {
                    WriteInlineTextCell(
                        writer,
                        ColumnRef(colNum, 1),
                        allHeaders[c],
                        StyleErrorHeader
                    );
                }
                else
                {
                    var (hdrText, hdrStyle) = ResolveHeaderCellFormatting(allHeaders[c]);
                    WriteInlineTextCell(writer, ColumnRef(colNum, 1), hdrText, hdrStyle);
                }
            }
            writer.WriteEndElement(); // Row 1

            uint rowIdx = 2;
            foreach (var rejected in spec.Rows)
            {
                ct.ThrowIfCancellationRequested();
                var isZebra = (rowIdx % 2) == 1;

                writer.WriteStartElement(new Row { RowIndex = rowIdx });
                for (var c = 0; c < cleanOrigHeaders.Count; c++)
                {
                    var hdr = cleanOrigHeaders[c];
                    rejected.OriginalCells.TryGetValue(hdr, out var val);
                    var (cellText, cellStyle) = ResolveXlsxInlineCellFormatting(val, isZebra);
                    WriteInlineTextCell(writer, ColumnRef(c + 1, (int)rowIdx), cellText, cellStyle);
                }

                var diagOffset = cleanOrigHeaders.Count;
                WriteInlineTextCell(
                    writer,
                    ColumnRef(diagOffset + 1, (int)rowIdx),
                    rejected.OriginalRowNumber.ToString(CultureInfo.InvariantCulture),
                    StyleErrorCell
                );
                WriteErrorDiagCell(
                    writer,
                    ColumnRef(diagOffset + 2, (int)rowIdx),
                    rejected.ErrorCode
                );
                WriteErrorDiagCell(
                    writer,
                    ColumnRef(diagOffset + 3, (int)rowIdx),
                    rejected.ErrorColumn
                );
                WriteErrorDiagCell(
                    writer,
                    ColumnRef(diagOffset + 4, (int)rowIdx),
                    rejected.ErrorMessage
                );
                WriteErrorDiagCell(
                    writer,
                    ColumnRef(diagOffset + 5, (int)rowIdx),
                    rejected.CascadeParentRef
                );

                writer.WriteEndElement();
                rowIdx++;
            }

            writer.WriteEndElement(); // SheetData
            if (allHeaders.Count > 0 && rowIdx > 2)
            {
                writer.WriteElement(
                    new AutoFilter
                    {
                        Reference = $"A1:{ColumnRef(allHeaders.Count, (int)(rowIdx - 1))}",
                    }
                );
            }
            writer.WriteEndElement(); // Worksheet
        }

        wbPart.Workbook.Save();
        return Task.CompletedTask;
    }

    private static void WriteErrorDiagCell(OpenXmlWriter writer, string cellRef, string? rawValue)
    {
        if (string.IsNullOrEmpty(rawValue))
        {
            WriteInlineTextCell(writer, cellRef, string.Empty, StyleErrorCell);
            return;
        }

        var style = NeedsXlsxQuotePrefix(rawValue) ? StyleErrorCellQuotePrefix : StyleErrorCell;
        WriteInlineTextCell(writer, cellRef, rawValue, style);
    }

    private static List<DataExchangeColumnDescriptor> GetImportableTemplateColumns(
        DataExchangeEntityDescriptor descriptor
    ) =>
        descriptor
            .Columns.Where(c => !DataExchangeSecurityPolicy.IsHardDeniedField(c.Key))
            .Where(c =>
                c.IsMappable
                && !c.IsAutoGenerated
                && c.Direction
                    is DataExchangeFieldDirection.Both
                        or DataExchangeFieldDirection.ImportOnly
            )
            .ToList();
}
