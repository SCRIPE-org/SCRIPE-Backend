using System.Globalization;
using System.Text.Json;
using Core.Application.DataExchange;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Core.Infrastructure.DataExchange;

public sealed partial class SpreadsheetStreamEngine
{
    private const int MaxMetaRows = 128;
    private const int MaxHeaderRowIndex = 100;
    private const int MaxColumnMapEntries = 512;
    private const int MaxMetaCellLength = 65_536;

    internal sealed record ParsedSheetMeta(
        string SheetName,
        string? EntityKey,
        string? SchemaFingerprint,
        int HeaderRowIndex,
        IReadOnlyDictionary<string, string> ColumnKeyMap
    );

    internal sealed record ParsedWorkbookMeta(
        IReadOnlyDictionary<string, string>? TemplateSchemaFingerprints,
        IReadOnlyDictionary<string, ParsedSheetMeta> SheetMetas
    );

    private static void WriteHiddenMetaWorksheet(
        WorkbookPart wbPart,
        Sheets sheets,
        uint sheetId,
        IReadOnlyList<MetaSheetEntry> entries
    )
    {
        var metaPart = wbPart.AddNewPart<WorksheetPart>();
        sheets.AppendChild(
            new Sheet
            {
                Id = wbPart.GetIdOfPart(metaPart),
                SheetId = sheetId,
                Name = "_scripe_meta",
                State = SheetStateValues.VeryHidden,
            }
        );

        using var writer = OpenXmlWriter.Create(metaPart);
        writer.WriteStartElement(new Worksheet());
        writer.WriteStartElement(new SheetData());

        writer.WriteStartElement(new Row { RowIndex = 1 });
        WriteInlineTextCell(writer, "A1", "SheetName", StyleText);
        WriteInlineTextCell(writer, "B1", "EntityKey", StyleText);
        WriteInlineTextCell(writer, "C1", "SchemaVersion", StyleText);
        WriteInlineTextCell(writer, "D1", "SchemaFingerprint", StyleText);
        WriteInlineTextCell(writer, "E1", "HeaderRowIndex", StyleText);
        WriteInlineTextCell(writer, "F1", "ColumnKeyMap", StyleText);
        writer.WriteEndElement();

        uint rowIdx = 2;
        foreach (var entry in entries)
        {
            var colMapJson =
                entry.ColumnKeyMap.Count > 0 ? JsonSerializer.Serialize(entry.ColumnKeyMap) : "{}";

            writer.WriteStartElement(new Row { RowIndex = rowIdx });
            WriteInlineTextCell(writer, ColumnRef(1, (int)rowIdx), entry.SheetName, StyleText);
            WriteInlineTextCell(
                writer,
                ColumnRef(2, (int)rowIdx),
                entry.EntityKey ?? string.Empty,
                StyleText
            );
            WriteInlineTextCell(writer, ColumnRef(3, (int)rowIdx), "2.0", StyleText);
            WriteInlineTextCell(
                writer,
                ColumnRef(4, (int)rowIdx),
                entry.SchemaFingerprint ?? string.Empty,
                StyleText
            );
            WriteInlineTextCell(
                writer,
                ColumnRef(5, (int)rowIdx),
                entry.HeaderRowIndex.ToString(CultureInfo.InvariantCulture),
                StyleText
            );
            WriteInlineTextCell(writer, ColumnRef(6, (int)rowIdx), colMapJson, StyleText);
            writer.WriteEndElement();
            rowIdx++;
        }

        writer.WriteEndElement(); // SheetData
        writer.WriteEndElement(); // Worksheet
    }

    internal sealed record MetaSheetEntry(
        string SheetName,
        string? EntityKey,
        string? SchemaFingerprint,
        int HeaderRowIndex,
        IReadOnlyDictionary<string, string> ColumnKeyMap
    );

    private static ParsedWorkbookMeta ReadWorkbookMeta(
        WorkbookPart workbookPart,
        string[] sharedStrings,
        CancellationToken ct
    )
    {
        var sheetDefs = workbookPart.Workbook.Sheets?.Elements<Sheet>() ?? [];
        foreach (var sheet in sheetDefs)
        {
            ct.ThrowIfCancellationRequested();
            var name = sheet.Name?.Value ?? string.Empty;
            if (!name.Equals("_scripe_meta", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (
                string.IsNullOrWhiteSpace(sheet.Id?.Value)
                || workbookPart.GetPartById(sheet.Id.Value) is not WorksheetPart metaWsPart
            )
            {
                break;
            }

            return ParseMetaWorksheet(metaWsPart, sharedStrings, ct);
        }

        return new ParsedWorkbookMeta(
            null,
            new Dictionary<string, ParsedSheetMeta>(StringComparer.OrdinalIgnoreCase)
        );
    }

    private static ParsedWorkbookMeta ParseMetaWorksheet(
        WorksheetPart metaWsPart,
        string[] sharedStrings,
        CancellationToken ct
    )
    {
        var fingerprints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sheetMetas = new Dictionary<string, ParsedSheetMeta>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var reader = OpenXmlReader.Create(metaWsPart);
            var sheetNameCol = 1;
            var entityKeyCol = 2;
            var fingerprintCol = 4;
            var headerRowIndexCol = -1;
            var columnKeyMapCol = -1;
            var headerParsed = false;
            var rowsRead = 0;

            while (reader.Read())
            {
                ct.ThrowIfCancellationRequested();
                if (reader.ElementType != typeof(Row) || reader.IsEndElement)
                {
                    continue;
                }

                rowsRead++;
                if (rowsRead > MaxMetaRows)
                {
                    break;
                }

                var rowElement = (Row)reader.LoadCurrentElement()!;
                var cells = ExtractRowCellValues(rowElement, sharedStrings);
                if (cells.Values.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                if (!headerParsed)
                {
                    headerParsed = true;
                    var matchedExplicitHeader = false;
                    var resolvedFingerprintCol = -1;

                    foreach (var (colIdx, rawHeader) in cells)
                    {
                        var header = OwaspSpreadsheetSecurityValidator
                            .SanitizeCellText(rawHeader)
                            .Trim();
                        if (header.Equals("SheetName", StringComparison.OrdinalIgnoreCase))
                        {
                            sheetNameCol = colIdx;
                            matchedExplicitHeader = true;
                        }
                        else if (header.Equals("EntityKey", StringComparison.OrdinalIgnoreCase))
                        {
                            entityKeyCol = colIdx;
                            matchedExplicitHeader = true;
                        }
                        else if (header.Equals("SchemaVersion", StringComparison.OrdinalIgnoreCase))
                        {
                            matchedExplicitHeader = true;
                        }
                        else if (
                            header.Equals("SchemaFingerprint", StringComparison.OrdinalIgnoreCase)
                        )
                        {
                            resolvedFingerprintCol = colIdx;
                            matchedExplicitHeader = true;
                        }
                        else if (
                            header.Equals("HeaderRowIndex", StringComparison.OrdinalIgnoreCase)
                        )
                        {
                            headerRowIndexCol = colIdx;
                            matchedExplicitHeader = true;
                        }
                        else if (header.Equals("ColumnKeyMap", StringComparison.OrdinalIgnoreCase))
                        {
                            columnKeyMapCol = colIdx;
                            matchedExplicitHeader = true;
                        }
                    }

                    if (matchedExplicitHeader)
                    {
                        fingerprintCol = resolvedFingerprintCol;
                        continue;
                    }
                }

                var sheetKey =
                    cells.TryGetValue(sheetNameCol, out var rawSheet)
                    && !string.IsNullOrWhiteSpace(rawSheet)
                        ? OwaspSpreadsheetSecurityValidator.SanitizeCellText(rawSheet).Trim()
                        : string.Empty;

                var entityKey =
                    cells.TryGetValue(entityKeyCol, out var rawEntity)
                    && !string.IsNullOrWhiteSpace(rawEntity)
                        ? OwaspSpreadsheetSecurityValidator.SanitizeCellText(rawEntity).Trim()
                        : string.Empty;

                string? fingerprint = null;
                if (
                    fingerprintCol > 0
                    && cells.TryGetValue(fingerprintCol, out var rawFingerprint)
                    && !string.IsNullOrWhiteSpace(rawFingerprint)
                )
                {
                    var sanitizedFp = OwaspSpreadsheetSecurityValidator
                        .SanitizeCellText(rawFingerprint)
                        .Trim();
                    if (!string.IsNullOrEmpty(sanitizedFp) && sanitizedFp.Length <= 128)
                    {
                        fingerprint = sanitizedFp;
                        if (!string.IsNullOrEmpty(sheetKey))
                        {
                            fingerprints[sheetKey] = sanitizedFp;
                        }

                        if (!string.IsNullOrEmpty(entityKey))
                        {
                            fingerprints.TryAdd(entityKey, sanitizedFp);
                        }
                    }
                }

                var headerRowIndex = 1;
                if (
                    headerRowIndexCol > 0
                    && cells.TryGetValue(headerRowIndexCol, out var rawHeaderRow)
                    && int.TryParse(
                        rawHeaderRow?.Trim(),
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out var parsedIdx
                    )
                    && parsedIdx is >= 1 and <= MaxHeaderRowIndex
                )
                {
                    headerRowIndex = parsedIdx;
                }

                IReadOnlyDictionary<string, string> columnKeyMap =
                    columnKeyMapCol > 0 && cells.TryGetValue(columnKeyMapCol, out var rawMap)
                        ? ParseUntrustedColumnKeyMap(rawMap)
                        : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                if (!string.IsNullOrEmpty(sheetKey))
                {
                    sheetMetas[sheetKey] = new ParsedSheetMeta(
                        sheetKey,
                        string.IsNullOrEmpty(entityKey) ? null : entityKey,
                        fingerprint,
                        headerRowIndex,
                        columnKeyMap
                    );
                }
            }

            return new ParsedWorkbookMeta(fingerprints.Count > 0 ? fingerprints : null, sheetMetas);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Legacy or malformed _scripe_meta sheets must never block upload inspection.
            return new ParsedWorkbookMeta(
                null,
                new Dictionary<string, ParsedSheetMeta>(StringComparer.OrdinalIgnoreCase)
            );
        }
    }

    private static Dictionary<string, string> ParseUntrustedColumnKeyMap(string? rawJson)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(rawJson) || rawJson.Length > MaxMetaCellLength)
        {
            return result;
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (result.Count >= MaxColumnMapEntries)
                {
                    break;
                }

                if (prop.Value.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var headerLabel = OwaspSpreadsheetSecurityValidator
                    .SanitizeCellText(prop.Name)
                    .Trim();
                var canonicalKey = OwaspSpreadsheetSecurityValidator
                    .SanitizeCellText(prop.Value.GetString())
                    .Trim();

                if (!IsSafeMappedColumnPair(headerLabel, canonicalKey))
                {
                    continue;
                }

                result[headerLabel] = canonicalKey;
            }
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        return result;
    }

    private static bool IsSafeMappedColumnPair(string headerLabel, string canonicalKey)
    {
        if (string.IsNullOrEmpty(headerLabel) || string.IsNullOrEmpty(canonicalKey))
        {
            return false;
        }

        if (headerLabel.Length > 256 || canonicalKey.Length > 128)
        {
            return false;
        }

        if (
            DataExchangeSecurityPolicy.IsHardDeniedField(canonicalKey)
            || DataExchangeInternalKeys.IsInternalKey(canonicalKey)
            || SpreadsheetValueNormalizer.LooksLikeRawGuid(canonicalKey)
        )
        {
            return false;
        }

        return true;
    }

    private static string ResolveMappedHeader(string rawHeader, ParsedSheetMeta? sheetMeta)
    {
        var clean = OwaspSpreadsheetSecurityValidator.SanitizeCellText(rawHeader).Trim();
        if (string.IsNullOrEmpty(clean) || sheetMeta is null || sheetMeta.ColumnKeyMap.Count == 0)
        {
            return clean;
        }

        return
            sheetMeta.ColumnKeyMap.TryGetValue(clean, out var canonicalKey)
            && !string.IsNullOrWhiteSpace(canonicalKey)
            ? canonicalKey
            : clean;
    }

    private static string[] LoadSharedStrings(WorkbookPart workbookPart)
    {
        var sstPart = workbookPart.SharedStringTablePart;
        if (sstPart?.SharedStringTable is null)
        {
            return [];
        }

        return sstPart
            .SharedStringTable.Elements<SharedStringItem>()
            .Select(item => item.InnerText)
            .ToArray();
    }

    private static Sheet? FindTargetSheet(WorkbookPart workbookPart, string? sheetName)
    {
        var sheets = workbookPart.Workbook.Sheets?.Elements<Sheet>().ToList() ?? [];
        if (sheets.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(sheetName))
        {
            var exact = sheets.FirstOrDefault(s =>
                string.Equals(s.Name?.Value, sheetName, StringComparison.OrdinalIgnoreCase)
            );
            if (exact is not null)
            {
                return exact;
            }
        }

        return sheets.FirstOrDefault(s =>
            s.Name?.Value is not null
            && !s.Name.Value.StartsWith("_scripe_", StringComparison.OrdinalIgnoreCase)
            && !s.Name.Value.Equals("Field Guide", StringComparison.OrdinalIgnoreCase)
        ) ?? sheets[0];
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
        {
            return cell.InlineString?.InnerText ?? cell.InnerText;
        }

        var raw = cell.CellValue?.InnerText;
        if (raw is null)
        {
            return null;
        }

        if (cell.DataType?.Value == CellValues.SharedString)
        {
            return
                int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var idx)
                && idx >= 0
                && idx < sharedStrings.Length
                ? sharedStrings[idx]
                : raw;
        }

        if (cell.DataType?.Value == CellValues.Boolean)
        {
            return raw == "1" ? "true" : "false";
        }

        return raw;
    }

    private static int ParseColumnIndex(string cellReference)
    {
        var sum = 0;
        foreach (var ch in cellReference)
        {
            if (char.IsLetter(ch))
            {
                sum = (sum * 26) + (char.ToUpperInvariant(ch) - 'A' + 1);
            }
            else
            {
                break;
            }
        }

        return sum > 0 ? sum : 1;
    }
}
