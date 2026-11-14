using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using ClosedXML.Excel;
using Core.Application.DataExchange;
using CsvHelper;
using CsvHelper.Configuration;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Core.Infrastructure.DataExchange;

/// <summary>
/// Low-memory forward-only streaming engine for .xlsx (OpenXML SAX Reader/Writer + ClosedXML templates),
/// .csv, and .tsv spreadsheets. Enforces OWASP guards, @ Text formatting, UTF-8 BOM, and formula neutralization.
/// </summary>
public sealed class SpreadsheetStreamEngine : ISpreadsheetStreamEngine
{
    public const int MaxSupportedDataRows = 50_000;
    private const int SamplePreviewRows = 5;
    private readonly OwaspSpreadsheetSecurityValidator _securityValidator = new();

    public async Task<SpreadsheetInspectResult> ValidateAndInspectAsync(
        Stream stream,
        string fileName,
        CancellationToken ct = default
    )
    {
        var format = await _securityValidator.ValidateStreamAsync(stream, fileName, ct);
        var sheets = new List<SpreadsheetSheetMetadata>();

        if (format == SpreadsheetFormat.Xlsx)
        {
            stream.Position = 0;
            using var doc = SpreadsheetDocument.Open(stream, isEditable: false);
            var workbookPart =
                doc.WorkbookPart
                ?? throw new InvalidOperationException("Invalid workbook: missing WorkbookPart.");

            var sharedStrings = LoadSharedStrings(workbookPart);
            var sheetDefs = workbookPart.Workbook.Sheets?.Elements<Sheet>() ?? [];

            foreach (var sheet in sheetDefs)
            {
                ct.ThrowIfCancellationRequested();
                var name = sheet.Name?.Value ?? "Sheet";
                // Ignore internal metadata/guide sheets if user re-uploads a downloaded multi-tab template
                if (
                    name.StartsWith("_scripe_", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Field Guide", StringComparison.OrdinalIgnoreCase)
                )
                {
                    continue;
                }

                if (
                    string.IsNullOrWhiteSpace(sheet.Id?.Value)
                    || workbookPart.GetPartById(sheet.Id.Value) is not WorksheetPart wsPart
                )
                {
                    continue;
                }

                var meta = await InspectWorksheetPartAsync(name, wsPart, sharedStrings, ct);
                sheets.Add(meta);
            }
        }
        else
        {
            var delimiter = format == SpreadsheetFormat.Tsv ? "\t" : ",";
            stream.Position = 0;
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true, leaveOpen: true);
            using var csv = new CsvReader(
                reader,
                new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    Delimiter = delimiter,
                    HasHeaderRecord = true,
                    TrimOptions = TrimOptions.None,
                    MissingFieldFound = null,
                    BadDataFound = null,
                }
            );

            if (!await csv.ReadAsync() || !csv.ReadHeader() || csv.HeaderRecord is null)
            {
                sheets.Add(new SpreadsheetSheetMetadata("Data", [], [], 0, true));
            }
            else
            {
                var headers = csv.HeaderRecord
                    .Select(h => OwaspSpreadsheetSecurityValidator.SanitizeCellText(h).Trim())
                    .Where(h => !string.IsNullOrEmpty(h))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var samples = new List<IReadOnlyDictionary<string, string?>>();
                var rowCount = 0;

                while (await csv.ReadAsync())
                {
                    ct.ThrowIfCancellationRequested();
                    rowCount++;
                    if (rowCount > MaxSupportedDataRows)
                        throw new InvalidOperationException(
                            $"Upload exceeds maximum supported limit of {MaxSupportedDataRows:N0} data rows."
                        );

                    if (samples.Count < SamplePreviewRows)
                    {
                        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                        for (var i = 0; i < headers.Count; i++)
                        {
                            dict[headers[i]] = csv.TryGetField<string>(i, out var val)
                                ? OwaspSpreadsheetSecurityValidator.SanitizeCellText(val)
                                : null;
                        }
                        samples.Add(dict);
                    }
                }

                sheets.Add(
                    new SpreadsheetSheetMetadata("Data", headers, samples, rowCount, rowCount == 0)
                );
            }
        }

        return new SpreadsheetInspectResult(format, fileName, stream.Length, sheets);
    }

    public async IAsyncEnumerable<SpreadsheetRow> ReadRowsAsync(
        Stream stream,
        string fileName,
        string? sheetName,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        var format = await _securityValidator.ValidateStreamAsync(stream, fileName, ct);

        if (format == SpreadsheetFormat.Xlsx)
        {
            stream.Position = 0;
            using var doc = SpreadsheetDocument.Open(stream, isEditable: false);
            var workbookPart =
                doc.WorkbookPart
                ?? throw new InvalidOperationException("Invalid workbook: missing WorkbookPart.");

            var sharedStrings = LoadSharedStrings(workbookPart);
            var targetSheet = FindTargetSheet(workbookPart, sheetName);
            if (targetSheet?.Id?.Value is null)
                yield break;

            if (workbookPart.GetPartById(targetSheet.Id.Value) is not WorksheetPart wsPart)
                yield break;

            var effectiveName = targetSheet.Name?.Value ?? sheetName ?? "Data";
            using var reader = OpenXmlReader.Create(wsPart);
            var columnHeaders = new Dictionary<int, string>();
            var headerParsed = false;
            var dataRowCount = 0;

            while (reader.Read())
            {
                ct.ThrowIfCancellationRequested();
                if (reader.ElementType != typeof(Row) || reader.IsEndElement)
                    continue;

                var rowElement = (Row)reader.LoadCurrentElement()!;
                var rowIndex = checked((int)(rowElement.RowIndex?.Value ?? 0));
                var cellsByColIndex = ExtractRowCellValues(rowElement, sharedStrings);

                if (!headerParsed)
                {
                    foreach (var (colIdx, rawHeader) in cellsByColIndex)
                    {
                        var cleanHeader = OwaspSpreadsheetSecurityValidator.SanitizeCellText(rawHeader).Trim();
                        if (!string.IsNullOrEmpty(cleanHeader))
                            columnHeaders[colIdx] = cleanHeader;
                    }
                    headerParsed = true;
                    continue;
                }

                // Skip completely blank trailing Excel rows
                if (cellsByColIndex.Values.All(string.IsNullOrWhiteSpace))
                    continue;

                dataRowCount++;
                if (dataRowCount > MaxSupportedDataRows)
                {
                    throw new InvalidOperationException(
                        $"Workbook sheet '{effectiveName}' exceeds the maximum limit of {MaxSupportedDataRows:N0} rows."
                    );
                }

                var rowDict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                foreach (var (colIdx, header) in columnHeaders)
                {
                    cellsByColIndex.TryGetValue(colIdx, out var cellVal);
                    rowDict[header] = cellVal is null
                        ? null
                        : OwaspSpreadsheetSecurityValidator.SanitizeCellText(cellVal);
                }

                yield return new SpreadsheetRow(effectiveName, rowIndex > 0 ? rowIndex : dataRowCount + 1, rowDict);
            }
        }
        else
        {
            var delimiter = format == SpreadsheetFormat.Tsv ? "\t" : ",";
            stream.Position = 0;
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true, leaveOpen: true);
            using var csv = new CsvReader(
                reader,
                new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    Delimiter = delimiter,
                    HasHeaderRecord = true,
                    TrimOptions = TrimOptions.None,
                    MissingFieldFound = null,
                    BadDataFound = null,
                }
            );

            if (!await csv.ReadAsync() || !csv.ReadHeader() || csv.HeaderRecord is null)
                yield break;

            var headers = csv.HeaderRecord
                .Select(h => OwaspSpreadsheetSecurityValidator.SanitizeCellText(h).Trim())
                .ToArray();

            var rowNumber = 1;
            var dataRowCount = 0;
            while (await csv.ReadAsync())
            {
                ct.ThrowIfCancellationRequested();
                rowNumber++;

                var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                var anyNonEmpty = false;
                for (var i = 0; i < headers.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(headers[i]))
                        continue;

                    var val = csv.TryGetField<string>(i, out var raw)
                        ? OwaspSpreadsheetSecurityValidator.SanitizeCellText(raw)
                        : null;
                    if (!string.IsNullOrWhiteSpace(val))
                        anyNonEmpty = true;

                    dict[headers[i]] = val;
                }

                if (!anyNonEmpty)
                    continue;

                dataRowCount++;
                if (dataRowCount > MaxSupportedDataRows)
                    throw new InvalidOperationException(
                        $"Delimited file exceeds maximum limit of {MaxSupportedDataRows:N0} rows."
                    );

                yield return new SpreadsheetRow(sheetName ?? "Data", rowNumber, dict);
            }
        }
    }

    public async Task WriteDataWorkbookAsync(
        Stream output,
        SpreadsheetFormat format,
        string sheetName,
        IReadOnlyList<DataExchangeColumnDescriptor> columns,
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> rows,
        bool includeArabicHeaders,
        CancellationToken ct = default
    )
    {
        var exportCols = columns
            .Where(c => !DataExchangeSecurityPolicy.IsHardDeniedField(c.Key))
            .Where(c => c.Direction is DataExchangeFieldDirection.Both or DataExchangeFieldDirection.ExportOnly or DataExchangeFieldDirection.SystemGenerated)
            .ToList();

        if (format is SpreadsheetFormat.Csv or SpreadsheetFormat.Tsv)
        {
            var delimiter = format == SpreadsheetFormat.Tsv ? "\t" : ",";
            await output.WriteAsync(Encoding.UTF8.GetPreamble(), ct);
            await using var sw = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true);
            await using var csv = new CsvWriter(
                sw,
                new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    Delimiter = delimiter,
                    HasHeaderRecord = true,
                    ShouldQuote = _ => true,
                }
            );

            foreach (var col in exportCols)
            {
                var headerLabel = includeArabicHeaders && !string.IsNullOrWhiteSpace(col.DisplayNameAr)
                    ? col.DisplayNameAr
                    : col.Key;
                csv.WriteField(CsvFormulaGuard.Neutralize(headerLabel));
            }
            await csv.NextRecordAsync();

            var count = 0;
            await foreach (var row in rows.WithCancellation(ct))
            {
                count++;
                if (count > MaxSupportedDataRows)
                    break;

                foreach (var col in exportCols)
                {
                    row.TryGetValue(col.Key, out var value);
                    csv.WriteField(CsvFormulaGuard.Neutralize(value));
                }
                await csv.NextRecordAsync();
            }

            await csv.FlushAsync();
            return;
        }

        // Streaming OpenXmlWriter for large .xlsx exports (low memory footprint)
        using var doc = SpreadsheetDocument.Create(output, SpreadsheetDocumentType.Workbook, autoSave: true);
        var wbPart = doc.AddWorkbookPart();
        wbPart.Workbook = new Workbook();

        // Add explicit Text ("@") cell style at StyleIndex = 1
        var stylesPart = wbPart.AddNewPart<WorkbookStylesPart>();
        stylesPart.Stylesheet = CreateTextStylesheet();
        stylesPart.Stylesheet.Save();

        var wsPart = wbPart.AddNewPart<WorksheetPart>();
        var sheets = wbPart.Workbook.AppendChild(new Sheets());
        sheets.AppendChild(
            new Sheet
            {
                Id = wbPart.GetIdOfPart(wsPart),
                SheetId = 1,
                Name = SanitizeWorksheetName(sheetName),
            }
        );

        using (var writer = OpenXmlWriter.Create(wsPart))
        {
            writer.WriteStartElement(new Worksheet());
            writer.WriteStartElement(new SheetData());

            // Header row
            writer.WriteStartElement(new Row { RowIndex = 1 });
            for (var c = 0; c < exportCols.Count; c++)
            {
                var col = exportCols[c];
                var headerText = includeArabicHeaders && !string.IsNullOrWhiteSpace(col.DisplayNameAr)
                    ? col.DisplayNameAr
                    : col.Key;
                WriteInlineTextCell(writer, ColumnRef(c + 1, 1), CsvFormulaGuard.Neutralize(headerText), styleIndex: 1);
            }
            writer.WriteEndElement(); // Row 1

            uint rowIdx = 2;
            await foreach (var row in rows.WithCancellation(ct))
            {
                ct.ThrowIfCancellationRequested();
                if (rowIdx - 1 > MaxSupportedDataRows)
                    break;

                writer.WriteStartElement(new Row { RowIndex = rowIdx });
                for (var c = 0; c < exportCols.Count; c++)
                {
                    var col = exportCols[c];
                    row.TryGetValue(col.Key, out var val);
                    var safe = CsvFormulaGuard.Neutralize(val);
                    WriteInlineTextCell(writer, ColumnRef(c + 1, (int)rowIdx), safe, styleIndex: 1);
                }
                writer.WriteEndElement();
                rowIdx++;
            }

            writer.WriteEndElement(); // SheetData
            writer.WriteEndElement(); // Worksheet
        }

        wbPart.Workbook.Save();
    }

    public async Task WriteMultiTabTemplateAsync(
        Stream output,
        SpreadsheetFormat format,
        IReadOnlyList<MultiTabTemplateSheetSpec> sheets,
        string locale = "en",
        CancellationToken ct = default
    )
    {
        if (sheets.Count == 0)
            throw new InvalidOperationException("At least one sheet specification is required.");

        var isAr = locale.StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        if (format is SpreadsheetFormat.Csv or SpreadsheetFormat.Tsv)
        {
            var first = sheets[0];
            var importCols = GetImportableTemplateColumns(first.Descriptor);
            var delimiter = format == SpreadsheetFormat.Tsv ? "\t" : ",";
            await output.WriteAsync(Encoding.UTF8.GetPreamble(), ct);
            await using var sw = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true);
            await using var csv = new CsvWriter(
                sw,
                new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    Delimiter = delimiter,
                    HasHeaderRecord = true,
                    ShouldQuote = _ => true,
                }
            );

            foreach (var col in importCols)
                csv.WriteField(CsvFormulaGuard.Neutralize(col.Key));
            await csv.NextRecordAsync();

            foreach (var col in importCols)
            {
                var sample = isAr ? (col.SampleValueAr ?? col.SampleValueEn) : col.SampleValueEn;
                csv.WriteField(CsvFormulaGuard.Neutralize(sample));
            }
            await csv.NextRecordAsync();
            await csv.FlushAsync();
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
                headerCell.Style.Font.FontColor = XLColor.FromHtml("#0F172A");
                headerCell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

                var sampleCell = ws.Cell(2, excelCol);
                var sampleText = isAr ? (col.SampleValueAr ?? col.SampleValueEn) : col.SampleValueEn;
                sampleCell.Value = CsvFormulaGuard.Neutralize(sampleText);

                // Attach native Excel dropdown validation for Enum / Bool columns (up to row 5000)
                if (col.AllowedValues is { Count: > 0 } && string.Join(",", col.AllowedValues).Length <= 240)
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
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F172A");
            cell.Style.Font.FontColor = XLColor.White;
        }

        var gRow = 2;
        foreach (var spec in sheets)
        {
            foreach (var col in GetImportableTemplateColumns(spec.Descriptor))
            {
                guide.Cell(gRow, 1).Value = spec.SheetName;
                guide.Cell(gRow, 2).Value = col.Key;
                guide.Cell(gRow, 3).Value = col.DisplayNameEn;
                guide.Cell(gRow, 4).Value = col.DisplayNameAr;
                guide.Cell(gRow, 5).Value = col.DataType.ToString();
                guide.Cell(gRow, 6).Value = col.IsRequired ? "REQUIRED" : "OPTIONAL";
                guide.Cell(gRow, 7).Value = col.AllowedValues is { Count: > 0 }
                    ? string.Join(" | ", col.AllowedValues)
                    : col.LookupEntityKey ?? string.Empty;
                guide.Cell(gRow, 8).Value = col.DescriptionEn ?? string.Empty;
                guide.Cell(gRow, 9).Value = col.DescriptionAr ?? string.Empty;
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
        var mRow = 2;
        foreach (var spec in sheets)
        {
            meta.Cell(mRow, 1).Value = spec.SheetName;
            meta.Cell(mRow, 2).Value = spec.EntityKey;
            meta.Cell(mRow, 3).Value = "1.0";
            mRow++;
        }

        wb.SaveAs(output);
    }

    public Task WriteRejectedWorkbookAsync(
        Stream output,
        IReadOnlyList<RejectedWorkbookSheetSpec> sheets,
        CancellationToken ct = default
    )
    {
        using var wb = new XLWorkbook();

        foreach (var spec in sheets)
        {
            ct.ThrowIfCancellationRequested();
            var ws = wb.Worksheets.Add(SanitizeWorksheetName(spec.SheetName));

            var diagHeaders = new[] { "_RowNumber", "_ErrorCode", "_ErrorColumn", "_ErrorMessage", "_CascadeParentRef" };
            var cleanOrigHeaders = spec.Headers
                .Where(h => !SpreadsheetValueNormalizer.IsDiagnosticHeader(h))
                .ToList();

            var allHeaders = cleanOrigHeaders.Concat(diagHeaders).ToList();

            for (var c = 0; c < allHeaders.Count; c++)
            {
                var excelCol = c + 1;
                ws.Column(excelCol).Style.NumberFormat.Format = "@";
                ws.Column(excelCol).Width = c >= cleanOrigHeaders.Count ? 26 : 20;

                var cell = ws.Cell(1, excelCol);
                cell.Value = allHeaders[c];
                cell.Style.Font.Bold = true;
                if (c >= cleanOrigHeaders.Count)
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF2F2");
                    cell.Style.Font.FontColor = XLColor.FromHtml("#991B1B");
                }
                else
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
                }
            }

            var rowIdx = 2;
            foreach (var rejected in spec.Rows)
            {
                ct.ThrowIfCancellationRequested();
                for (var c = 0; c < cleanOrigHeaders.Count; c++)
                {
                    var hdr = cleanOrigHeaders[c];
                    rejected.OriginalCells.TryGetValue(hdr, out var val);
                    ws.Cell(rowIdx, c + 1).Value = CsvFormulaGuard.Neutralize(val);
                }

                var diagOffset = cleanOrigHeaders.Count;
                ws.Cell(rowIdx, diagOffset + 1).Value = rejected.OriginalRowNumber.ToString(CultureInfo.InvariantCulture);
                ws.Cell(rowIdx, diagOffset + 2).Value = CsvFormulaGuard.Neutralize(rejected.ErrorCode);
                ws.Cell(rowIdx, diagOffset + 3).Value = CsvFormulaGuard.Neutralize(rejected.ErrorColumn);
                ws.Cell(rowIdx, diagOffset + 4).Value = CsvFormulaGuard.Neutralize(rejected.ErrorMessage);
                ws.Cell(rowIdx, diagOffset + 5).Value = CsvFormulaGuard.Neutralize(rejected.CascadeParentRef);
                rowIdx++;
            }

            ws.SheetView.FreezeRows(1);
        }

        wb.SaveAs(output);
        return Task.CompletedTask;
    }

    private static List<DataExchangeColumnDescriptor> GetImportableTemplateColumns(
        DataExchangeEntityDescriptor descriptor
    ) =>
        descriptor.Columns
            .Where(c => !DataExchangeSecurityPolicy.IsHardDeniedField(c.Key))
            .Where(c => c.IsMappable && !c.IsAutoGenerated && c.Direction is DataExchangeFieldDirection.Both or DataExchangeFieldDirection.ImportOnly)
            .ToList();

    private static string[] LoadSharedStrings(WorkbookPart workbookPart)
    {
        var sstPart = workbookPart.SharedStringTablePart;
        if (sstPart?.SharedStringTable is null)
            return [];

        return sstPart.SharedStringTable.Elements<SharedStringItem>()
            .Select(item => item.InnerText)
            .ToArray();
    }

    private static Sheet? FindTargetSheet(WorkbookPart workbookPart, string? sheetName)
    {
        var sheets = workbookPart.Workbook.Sheets?.Elements<Sheet>().ToList() ?? [];
        if (sheets.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(sheetName))
        {
            var exact = sheets.FirstOrDefault(s =>
                string.Equals(s.Name?.Value, sheetName, StringComparison.OrdinalIgnoreCase)
            );
            if (exact is not null)
                return exact;
        }

        return sheets.FirstOrDefault(s =>
            s.Name?.Value is not null
            && !s.Name.Value.StartsWith("_scripe_", StringComparison.OrdinalIgnoreCase)
            && !s.Name.Value.Equals("Field Guide", StringComparison.OrdinalIgnoreCase)
        ) ?? sheets[0];
    }

    private static Task<SpreadsheetSheetMetadata> InspectWorksheetPartAsync(
        string sheetName,
        WorksheetPart wsPart,
        string[] sharedStrings,
        CancellationToken ct
    )
    {
        using var reader = OpenXmlReader.Create(wsPart);
        var headersByCol = new SortedDictionary<int, string>();
        var samples = new List<IReadOnlyDictionary<string, string?>>();
        var headerParsed = false;
        var rowCount = 0;

        while (reader.Read())
        {
            ct.ThrowIfCancellationRequested();
            if (reader.ElementType != typeof(Row) || reader.IsEndElement)
                continue;

            var rowElement = (Row)reader.LoadCurrentElement()!;
            var cells = ExtractRowCellValues(rowElement, sharedStrings);

            if (!headerParsed)
            {
                foreach (var (colIdx, rawHeader) in cells)
                {
                    var clean = OwaspSpreadsheetSecurityValidator.SanitizeCellText(rawHeader).Trim();
                    if (!string.IsNullOrEmpty(clean))
                        headersByCol[colIdx] = clean;
                }
                headerParsed = true;
                continue;
            }

            if (cells.Values.All(string.IsNullOrWhiteSpace))
                continue;

            rowCount++;
            if (rowCount > MaxSupportedDataRows)
                throw new InvalidOperationException(
                    $"Sheet '{sheetName}' exceeds maximum limit of {MaxSupportedDataRows:N0} rows."
                );

            if (samples.Count < SamplePreviewRows)
            {
                var sample = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                foreach (var (colIdx, header) in headersByCol)
                {
                    cells.TryGetValue(colIdx, out var val);
                    sample[header] = val is null
                        ? null
                        : OwaspSpreadsheetSecurityValidator.SanitizeCellText(val);
                }
                samples.Add(sample);
            }
        }

        var distinctHeaders = headersByCol.Values
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Task.FromResult(
            new SpreadsheetSheetMetadata(sheetName, distinctHeaders, samples, rowCount, rowCount == 0)
        );
    }

    private static Dictionary<int, string?> ExtractRowCellValues(Row row, string[] sharedStrings)
    {
        var result = new Dictionary<int, string?>();
        var fallbackCol = 1;

        foreach (var cell in row.Elements<Cell>())
        {
            var colIndex = cell.CellReference?.Value is { Length: > 0 } cellRef
                ? ParseColumnIndex(cellRef)
                : fallbackCol;
            fallbackCol = colIndex + 1;

            result[colIndex] = ReadCellValue(cell, sharedStrings);
        }

        return result;
    }

    private static string? ReadCellValue(Cell cell, string[] sharedStrings)
    {
        if (cell.DataType?.Value == CellValues.InlineString)
            return cell.InlineString?.InnerText ?? cell.InnerText;

        var raw = cell.CellValue?.InnerText;
        if (raw is null)
            return null;

        if (cell.DataType?.Value == CellValues.SharedString)
        {
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var idx)
                && idx >= 0
                && idx < sharedStrings.Length
                ? sharedStrings[idx]
                : raw;
        }

        if (cell.DataType?.Value == CellValues.Boolean)
            return raw == "1" ? "true" : "false";

        return raw;
    }

    private static int ParseColumnIndex(string cellReference)
    {
        var sum = 0;
        foreach (var ch in cellReference)
        {
            if (char.IsLetter(ch))
                sum = sum * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            else
                break;
        }
        return sum > 0 ? sum : 1;
    }

    private static string ColumnRef(int columnIndex, int rowIndex)
    {
        var col = string.Empty;
        var dividend = columnIndex;
        while (dividend > 0)
        {
            var modulo = (dividend - 1) % 26;
            col = (char)('A' + modulo) + col;
            dividend = (dividend - modulo) / 26;
        }
        return col + rowIndex.ToString(CultureInfo.InvariantCulture);
    }

    private static void WriteInlineTextCell(OpenXmlWriter writer, string cellRef, string text, uint styleIndex)
    {
        var cell = new Cell
        {
            CellReference = cellRef,
            DataType = CellValues.InlineString,
            StyleIndex = styleIndex,
        };
        writer.WriteStartElement(cell);
        writer.WriteElement(new InlineString(new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
        writer.WriteEndElement();
    }

    private static Stylesheet CreateTextStylesheet() =>
        new(
            new Fonts(new Font()),
            new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }), new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
            new Borders(new Border()),
            new CellFormats(
                new CellFormat(),
                new CellFormat { NumberFormatId = 49, ApplyNumberFormat = true } // 49 = "@" Text format in OOXML
            )
        );

    private static string SanitizeWorksheetName(string name)
    {
        var clean = string.IsNullOrWhiteSpace(name) ? "Data" : name.Trim();
        foreach (var invalid in new[] { '\\', '/', '?', '*', '[', ']', ':' })
            clean = clean.Replace(invalid, '_');
        return clean.Length > 31 ? clean[..31] : clean;
    }
}
