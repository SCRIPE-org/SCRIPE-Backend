using System.Globalization;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Infrastructure.Documents;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Core.Infrastructure.DataExchange;

public sealed partial class SpreadsheetStreamEngine
{
    /// <summary>
    /// Streams a styled, localized XLSX/CSV/TSV data workbook with optional tenant branding,
    /// optional <c>Summary</c> KPI worksheet, and hidden <c>_scripe_meta</c> round-trip metadata.
    /// </summary>
    public async Task WriteStyledDataWorkbookAsync(
        Stream output,
        CoreDocumentFormat format,
        string sheetName,
        IReadOnlyList<DataExchangeColumnDescriptor> columns,
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> rows,
        DocumentBrandContext brand,
        string? entityKey = null,
        string? schemaFingerprint = null,
        IReadOnlyList<ReportKpiCard>? summaryKpis = null,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(brand);

        if (format is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv)
        {
            var delimiter = format == CoreDocumentFormat.Tsv ? "\t" : ",";
            var exportColsDelim = FilterExportableColumns(columns);
            var headers = exportColsDelim
                .Select(c => ResolveLocalizedColumnHeader(c, brand.IsRtl))
                .ToList();
            var keys = exportColsDelim.Select(c => c.Key).ToList();
            await ScripeCsvWriter.WriteAsync(
                output,
                delimiter,
                headers,
                keys,
                rows,
                MaxSupportedDataRows,
                ct
            );
            return;
        }

        if (format != CoreDocumentFormat.Xlsx)
        {
            throw new NotSupportedException(
                $"Format '{format}' is not supported by {nameof(WriteStyledDataWorkbookAsync)}."
            );
        }

        var palette = ResolvedDocumentPalette.Resolve(brand);
        await WriteXlsxDataWorkbookCoreAsync(
            output,
            sheetName,
            columns,
            rows,
            includeArabicHeaders: brand.IsRtl,
            palette.PrimaryHex,
            palette.AccentHex,
            entityKey,
            schemaFingerprint,
            summaryKpis,
            palette,
            ct
        );
    }

    /// <summary>
    /// Builds a multi-sheet Executive or Operational XLSX report containing an <c>Executive Summary</c>
    /// (or <c>Summary</c>) sheet with KPI cards, metadata, and applied filters, followed by one styled
    /// worksheet per <see cref="ReportTableSection"/>.
    /// </summary>
    public Task<byte[]> WriteReportWorkbookAsync(
        ReportDocumentModel model,
        DocumentBrandContext brand,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(brand);
        ct.ThrowIfCancellationRequested();

        var palette = ResolvedDocumentPalette.Resolve(brand);
        using var ms = new MemoryStream();
        using (
            var doc = SpreadsheetDocument.Create(
                ms,
                SpreadsheetDocumentType.Workbook,
                autoSave: true
            )
        )
        {
            var wbPart = doc.AddWorkbookPart();
            wbPart.Workbook = new Workbook();

            var stylesPart = wbPart.AddNewPart<WorkbookStylesPart>();
            stylesPart.Stylesheet = CreateNexusStylesheet(palette.PrimaryHex, palette.AccentHex);
            stylesPart.Stylesheet.Save();

            var wbSheets = wbPart.Workbook.AppendChild(new Sheets());
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            uint sheetId = 1;

            var summaryName = UniqueSheetName(
                model.ArtifactClass == DocumentArtifactClass.ExecutiveReport
                    ? "Executive Summary"
                    : "Summary",
                usedNames
            );
            WriteReportSummarySheet(wbPart, wbSheets, sheetId++, summaryName, model, palette);

            if (model.Sections is { Count: > 0 })
            {
                var metaEntries = new List<MetaSheetEntry>();
                foreach (var section in model.Sections)
                {
                    ct.ThrowIfCancellationRequested();
                    var sectionSheetName = UniqueSheetName(section.Title, usedNames);
                    var keyMap = WriteReportSectionSheet(
                        wbPart,
                        wbSheets,
                        sheetId++,
                        sectionSheetName,
                        section,
                        palette
                    );
                    metaEntries.Add(
                        new MetaSheetEntry(
                            sectionSheetName,
                            model.ReportKey,
                            null,
                            HeaderRowIndex: 1,
                            keyMap
                        )
                    );
                }

                WriteHiddenMetaWorksheet(wbPart, wbSheets, sheetId, metaEntries);
            }

            wbPart.Workbook.Save();
        }

        return Task.FromResult(ms.ToArray());
    }

    private static void WriteReportSummarySheet(
        WorkbookPart wbPart,
        Sheets wbSheets,
        uint sheetId,
        string sheetName,
        ReportDocumentModel model,
        ResolvedDocumentPalette palette
    )
    {
        var wsPart = wbPart.AddNewPart<WorksheetPart>();
        wbSheets.AppendChild(
            new Sheet
            {
                Id = wbPart.GetIdOfPart(wsPart),
                SheetId = sheetId,
                Name = sheetName,
            }
        );

        using var writer = OpenXmlWriter.Create(wsPart);
        writer.WriteStartElement(new Worksheet());
        WriteSheetViews(writer, palette.IsRtl, freezeFirstRow: false);
        WriteColumnsDefinition(writer, [28.0, 28.0, 28.0, 28.0]);
        writer.WriteStartElement(new SheetData());

        uint rowIdx = 1;

        // Title Banner Row
        writer.WriteStartElement(
            new Row
            {
                RowIndex = rowIdx,
                Height = 28,
                CustomHeight = true,
            }
        );
        var brandPrefix =
            palette.ShowScripeMark
            && !palette.DisplayName.Equals("SCRIPE", StringComparison.OrdinalIgnoreCase)
                ? $"SCRIPE  •  {palette.DisplayName}"
                : palette.DisplayName;
        WriteInlineTextCell(writer, ColumnRef(1, (int)rowIdx), model.Title, StyleBannerTitle);
        WriteInlineTextCell(writer, ColumnRef(2, (int)rowIdx), brandPrefix, StyleBannerTitle);
        WriteInlineTextCell(
            writer,
            ColumnRef(3, (int)rowIdx),
            model.CategoryBadge ?? model.ArtifactClass.ToString(),
            StyleAccentBadge
        );
        WriteInlineTextCell(
            writer,
            ColumnRef(4, (int)rowIdx),
            model.ScopeBadgeLabel ?? string.Empty,
            StyleAccentBadge
        );
        writer.WriteEndElement();
        rowIdx += 2;

        // Metadata Block
        WriteSummaryKvRow(
            writer,
            ref rowIdx,
            palette.IsRtl ? "تاريخ الإنشاء" : "Generated At (UTC)",
            model.GeneratedAtUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
        );
        if (!string.IsNullOrWhiteSpace(model.GeneratedByDisplay))
        {
            WriteSummaryKvRow(
                writer,
                ref rowIdx,
                palette.IsRtl ? "أنشئ بواسطة" : "Generated By",
                model.GeneratedByDisplay
            );
        }
        if (model.PeriodFromUtc.HasValue || model.PeriodToUtc.HasValue)
        {
            WriteSummaryKvRow(
                writer,
                ref rowIdx,
                palette.IsRtl ? "الفترة" : "Period",
                $"{model.PeriodFromUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—"} → {model.PeriodToUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—"}"
            );
        }

        if (model.AppliedFilters is { Count: > 0 })
        {
            rowIdx++;
            writer.WriteStartElement(new Row { RowIndex = rowIdx });
            WriteInlineTextCell(
                writer,
                ColumnRef(1, (int)rowIdx),
                palette.IsRtl ? "الفلاتر المطبقة" : "Applied Filters",
                StyleSectionLabel
            );
            writer.WriteEndElement();
            rowIdx++;

            foreach (var filter in model.AppliedFilters)
            {
                WriteSummaryKvRow(writer, ref rowIdx, filter.Key, filter.Value);
            }
        }

        if (model.KpiCards is { Count: > 0 })
        {
            rowIdx++;
            writer.WriteStartElement(new Row { RowIndex = rowIdx });
            WriteInlineTextCell(
                writer,
                ColumnRef(1, (int)rowIdx),
                palette.IsRtl ? "مؤشرات الأداء" : "Key Performance Indicators",
                StyleSectionLabel
            );
            writer.WriteEndElement();
            rowIdx++;

            writer.WriteStartElement(new Row { RowIndex = rowIdx });
            for (var c = 0; c < Math.Min(4, model.KpiCards.Count); c++)
            {
                var (lblText, lblStyle) = ResolveHeaderCellFormatting(model.KpiCards[c].Label);
                WriteInlineTextCell(writer, ColumnRef(c + 1, (int)rowIdx), lblText, lblStyle);
            }
            writer.WriteEndElement();
            rowIdx++;

            writer.WriteStartElement(new Row { RowIndex = rowIdx });
            for (var c = 0; c < Math.Min(4, model.KpiCards.Count); c++)
            {
                var kpi = model.KpiCards[c];
                var display = string.IsNullOrWhiteSpace(kpi.DeltaText)
                    ? kpi.Value
                    : $"{kpi.Value} ({kpi.DeltaText})";
                var safeVal = NeedsXlsxQuotePrefix(display) ? "'" + display : display;
                WriteInlineTextCell(writer, ColumnRef(c + 1, (int)rowIdx), safeVal, StyleKpiValue);
            }
            writer.WriteEndElement();
        }

        writer.WriteEndElement(); // SheetData
        writer.WriteEndElement(); // Worksheet
    }

    private static void WriteSummaryKvRow(
        OpenXmlWriter writer,
        ref uint rowIdx,
        string key,
        string? value
    )
    {
        writer.WriteStartElement(new Row { RowIndex = rowIdx });
        var (kText, _) = ResolveXlsxInlineCellFormatting(key, isZebraRow: false);
        var (vText, vStyle) = ResolveXlsxInlineCellFormatting(value, isZebraRow: true);
        WriteInlineTextCell(writer, ColumnRef(1, (int)rowIdx), kText, StyleSectionLabel);
        WriteInlineTextCell(writer, ColumnRef(2, (int)rowIdx), vText, vStyle);
        writer.WriteEndElement();
        rowIdx++;
    }

    private static Dictionary<string, string> WriteReportSectionSheet(
        WorkbookPart wbPart,
        Sheets wbSheets,
        uint sheetId,
        string sheetName,
        ReportTableSection section,
        ResolvedDocumentPalette palette
    )
    {
        var wsPart = wbPart.AddNewPart<WorksheetPart>();
        wbSheets.AppendChild(
            new Sheet
            {
                Id = wbPart.GetIdOfPart(wsPart),
                SheetId = sheetId,
                Name = sheetName,
            }
        );

        var cols = section
            .Columns.Where(c =>
                !DataExchangeSecurityPolicy.IsHardDeniedField(c.Key)
                && !DataExchangeInternalKeys.IsInternalKey(c.Key)
            )
            .ToList();

        var keyMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var widths = new List<double>(cols.Count);
        var headerTexts = new List<string>(cols.Count);
        foreach (var c in cols)
        {
            var hdr =
                palette.IsRtl && !string.IsNullOrWhiteSpace(c.HeaderAr) ? c.HeaderAr : c.HeaderEn;
            headerTexts.Add(hdr);
            keyMap[hdr] = c.Key;
            widths.Add(CalculateColumnWidth(hdr, MapColumnKindToDataExchangeType(c.Kind)));
        }

        using var writer = OpenXmlWriter.Create(wsPart);
        writer.WriteStartElement(new Worksheet());
        WriteSheetViews(writer, palette.IsRtl, freezeFirstRow: cols.Count > 0);
        WriteColumnsDefinition(writer, widths);
        writer.WriteStartElement(new SheetData());

        writer.WriteStartElement(new Row { RowIndex = 1 });
        for (var c = 0; c < cols.Count; c++)
        {
            var (hdrText, hdrStyle) = ResolveHeaderCellFormatting(headerTexts[c]);
            WriteInlineTextCell(writer, ColumnRef(c + 1, 1), hdrText, hdrStyle);
        }
        writer.WriteEndElement();

        uint rowIdx = 2;
        foreach (var row in section.Rows)
        {
            if (rowIdx - 1 > MaxSupportedDataRows)
            {
                break;
            }

            var isZebra = (rowIdx % 2) == 1;
            writer.WriteStartElement(new Row { RowIndex = rowIdx });
            for (var c = 0; c < cols.Count; c++)
            {
                var col = cols[c];
                row.TryGetValue(col.Key, out var val);
                WriteTypedDataCell(
                    writer,
                    ColumnRef(c + 1, (int)rowIdx),
                    val,
                    MapColumnKindToDataExchangeType(col.Kind),
                    isZebra
                );
            }
            writer.WriteEndElement();
            rowIdx++;
        }

        writer.WriteEndElement(); // SheetData
        if (cols.Count > 0 && rowIdx > 2)
        {
            writer.WriteElement(
                new AutoFilter { Reference = $"A1:{ColumnRef(cols.Count, (int)(rowIdx - 1))}" }
            );
        }
        writer.WriteEndElement(); // Worksheet

        return keyMap;
    }

    private static DataExchangeColumnType MapColumnKindToDataExchangeType(ReportColumnKind kind) =>
        kind switch
        {
            ReportColumnKind.Number => DataExchangeColumnType.Int,
            ReportColumnKind.Currency or ReportColumnKind.Percent => DataExchangeColumnType.Decimal,
            ReportColumnKind.Date => DataExchangeColumnType.Date,
            ReportColumnKind.DateTime => DataExchangeColumnType.DateTime,
            ReportColumnKind.Phone => DataExchangeColumnType.Phone,
            _ => DataExchangeColumnType.String,
        };

    private static string UniqueSheetName(string rawName, HashSet<string> usedNames)
    {
        var baseName = SanitizeWorksheetName(rawName);
        if (usedNames.Add(baseName))
        {
            return baseName;
        }

        for (var i = 2; i < 100; i++)
        {
            var suffix = $" ({i})";
            var maxBaseLen = 31 - suffix.Length;
            var candidate =
                (baseName.Length > maxBaseLen ? baseName[..maxBaseLen] : baseName) + suffix;
            if (usedNames.Add(candidate))
            {
                return candidate;
            }
        }

        return baseName;
    }
}
