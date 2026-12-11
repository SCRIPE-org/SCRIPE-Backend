using System.Globalization;
using System.Text.RegularExpressions;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Infrastructure.Documents;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Core.Infrastructure.DataExchange;

public sealed partial class SpreadsheetStreamEngine
{
    private const uint StyleDefault = 0;
    private const uint StyleText = 1;
    private const uint StyleTextQuotePrefix = 2;
    private const uint StyleHeader = 3;
    private const uint StyleHeaderQuotePrefix = 4;
    private const uint StyleInt = 5;
    private const uint StyleDecimal = 6;
    private const uint StyleDate = 7;
    private const uint StyleDateTime = 8;
    private const uint StyleZebraText = 9;
    private const uint StyleErrorHeader = 10;
    private const uint StyleErrorCell = 11;
    private const uint StyleErrorCellQuotePrefix = 12;
    private const uint StyleBannerTitle = 13;
    private const uint StyleAccentBadge = 14;
    private const uint StyleKpiValue = 15;
    private const uint StyleSectionLabel = 16;
    private const uint StyleZebraInt = 17;
    private const uint StyleZebraDecimal = 18;
    private const uint StyleZebraDate = 19;
    private const uint StyleZebraDateTime = 20;

    private static Stylesheet CreateNexusStylesheet(
        string? primaryHex = null,
        string? accentHex = null
    )
    {
        var primary = DocumentColorHelper.NormalizeHex(primaryHex, NexusDocumentPalette.VoidHex);
        var primaryInk = DocumentColorHelper.PickAccessibleInk(primary);
        var accent = DocumentColorHelper.NormalizeHex(
            accentHex,
            NexusDocumentPalette.SignalLimeHex
        );
        var accentInk = DocumentColorHelper.PickAccessibleInk(accent);

        var numFmts = new NumberingFormats(
            new NumberingFormat { NumberFormatId = 164, FormatCode = "#,##0" },
            new NumberingFormat { NumberFormatId = 165, FormatCode = "#,##0.00" },
            new NumberingFormat { NumberFormatId = 166, FormatCode = "yyyy-mm-dd" },
            new NumberingFormat { NumberFormatId = 167, FormatCode = "yyyy-mm-dd hh:mm" }
        )
        {
            Count = 4,
        };

        var fonts = new Fonts(
            // 0: Default body font
            new Font(
                new FontSize { Val = 10 },
                new Color { Rgb = ToArgb(NexusDocumentPalette.TextPrimaryHex) },
                new FontName { Val = "Calibri" }
            ),
            // 1: Header Bold
            new Font(
                new Bold(),
                new FontSize { Val = 10 },
                new Color { Rgb = ToArgb(primaryInk) },
                new FontName { Val = "Calibri" }
            ),
            // 2: Error Header Bold
            new Font(
                new Bold(),
                new FontSize { Val = 10 },
                new Color { Rgb = ToArgb(NexusDocumentPalette.DestructiveHex) },
                new FontName { Val = "Calibri" }
            ),
            // 3: Error Cell Regular
            new Font(
                new FontSize { Val = 10 },
                new Color { Rgb = ToArgb(NexusDocumentPalette.DestructiveHex) },
                new FontName { Val = "Calibri" }
            ),
            // 4: KPI Value Bold
            new Font(
                new Bold(),
                new FontSize { Val = 14 },
                new Color { Rgb = ToArgb(NexusDocumentPalette.VoidHex) },
                new FontName { Val = "Calibri" }
            ),
            // 5: Banner Title Bold
            new Font(
                new Bold(),
                new FontSize { Val = 13 },
                new Color { Rgb = ToArgb(primaryInk) },
                new FontName { Val = "Calibri" }
            ),
            // 6: Accent Badge Bold
            new Font(
                new Bold(),
                new FontSize { Val = 10 },
                new Color { Rgb = ToArgb(accentInk) },
                new FontName { Val = "Calibri" }
            ),
            // 7: Section Label Bold
            new Font(
                new Bold(),
                new FontSize { Val = 10 },
                new Color { Rgb = ToArgb(NexusDocumentPalette.TextPrimaryHex) },
                new FontName { Val = "Calibri" }
            )
        )
        {
            Count = 8,
        };

        var fills = new Fills(
            new Fill(new PatternFill { PatternType = PatternValues.None }),
            new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
            // 2: Primary dark fill
            new Fill(
                new PatternFill(new ForegroundColor { Rgb = ToArgb(primary) })
                {
                    PatternType = PatternValues.Solid,
                }
            ),
            // 3: Zebra light ground fill
            new Fill(
                new PatternFill(
                    new ForegroundColor { Rgb = ToArgb(NexusDocumentPalette.LightGroundHex) }
                )
                {
                    PatternType = PatternValues.Solid,
                }
            ),
            // 4: Error header fill
            new Fill(
                new PatternFill(
                    new ForegroundColor
                    {
                        Rgb = ToArgb(NexusDocumentPalette.DestructiveSoftFillHex),
                    }
                )
                {
                    PatternType = PatternValues.Solid,
                }
            ),
            // 5: Error cell soft fill
            new Fill(
                new PatternFill(new ForegroundColor { Rgb = "FFFEF2F2" })
                {
                    PatternType = PatternValues.Solid,
                }
            ),
            // 6: Accent fill
            new Fill(
                new PatternFill(new ForegroundColor { Rgb = ToArgb(accent) })
                {
                    PatternType = PatternValues.Solid,
                }
            ),
            // 7: Subtle neutral fill
            new Fill(
                new PatternFill(
                    new ForegroundColor { Rgb = ToArgb(NexusDocumentPalette.SurfaceSubtleHex) }
                )
                {
                    PatternType = PatternValues.Solid,
                }
            )
        )
        {
            Count = 8,
        };

        var borders = new Borders(
            new Border(),
            new Border(
                new LeftBorder
                {
                    Style = BorderStyleValues.Thin,
                    Color = new Color { Rgb = ToArgb(NexusDocumentPalette.HairlineHex) },
                },
                new RightBorder
                {
                    Style = BorderStyleValues.Thin,
                    Color = new Color { Rgb = ToArgb(NexusDocumentPalette.HairlineHex) },
                },
                new TopBorder
                {
                    Style = BorderStyleValues.Thin,
                    Color = new Color { Rgb = ToArgb(NexusDocumentPalette.HairlineHex) },
                },
                new BottomBorder
                {
                    Style = BorderStyleValues.Thin,
                    Color = new Color { Rgb = ToArgb(NexusDocumentPalette.HairlineHex) },
                }
            )
        )
        {
            Count = 2,
        };

        var cellFormats = new CellFormats(
            // 0: Default
            new CellFormat(),
            // 1: @ Text
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 0,
                FillId = 0,
                BorderId = 0,
                ApplyNumberFormat = true,
            },
            // 2: @ Text + QuotePrefix
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 0,
                FillId = 0,
                BorderId = 0,
                ApplyNumberFormat = true,
                QuotePrefix = true,
            },
            // 3: Header Dark + Bold + @ Text
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 1,
                FillId = 2,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 4: Header Dark + Bold + @ Text + QuotePrefix
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 1,
                FillId = 2,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
                ApplyBorder = true,
                QuotePrefix = true,
            },
            // 5: Integer
            new CellFormat
            {
                NumberFormatId = 164,
                FontId = 0,
                FillId = 0,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyBorder = true,
            },
            // 6: Decimal
            new CellFormat
            {
                NumberFormatId = 165,
                FontId = 0,
                FillId = 0,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyBorder = true,
            },
            // 7: Date
            new CellFormat
            {
                NumberFormatId = 166,
                FontId = 0,
                FillId = 0,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyBorder = true,
            },
            // 8: DateTime
            new CellFormat
            {
                NumberFormatId = 167,
                FontId = 0,
                FillId = 0,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyBorder = true,
            },
            // 9: Zebra Text
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 0,
                FillId = 3,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 10: Error Header
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 2,
                FillId = 4,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 11: Error Cell
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 3,
                FillId = 5,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 12: Error Cell + QuotePrefix
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 3,
                FillId = 5,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
                ApplyBorder = true,
                QuotePrefix = true,
            },
            // 13: Banner Title
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 5,
                FillId = 2,
                BorderId = 0,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
            },
            // 14: Accent Badge
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 6,
                FillId = 6,
                BorderId = 0,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
            },
            // 15: KPI Value
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 4,
                FillId = 3,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 16: Section Label Bold
            new CellFormat
            {
                NumberFormatId = 49,
                FontId = 7,
                FillId = 7,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFont = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 17: Zebra Integer
            new CellFormat
            {
                NumberFormatId = 164,
                FontId = 0,
                FillId = 3,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 18: Zebra Decimal
            new CellFormat
            {
                NumberFormatId = 165,
                FontId = 0,
                FillId = 3,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 19: Zebra Date
            new CellFormat
            {
                NumberFormatId = 166,
                FontId = 0,
                FillId = 3,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFill = true,
                ApplyBorder = true,
            },
            // 20: Zebra DateTime
            new CellFormat
            {
                NumberFormatId = 167,
                FontId = 0,
                FillId = 3,
                BorderId = 1,
                ApplyNumberFormat = true,
                ApplyFill = true,
                ApplyBorder = true,
            }
        )
        {
            Count = 21,
        };

        return new Stylesheet(numFmts, fonts, fills, borders, cellFormats);
    }

    private static string ToArgb(string hex)
    {
        var normalized = DocumentColorHelper.NormalizeHex(hex, NexusDocumentPalette.VoidHex);
        return "FF" + normalized[1..];
    }

    private static void WriteSheetViews(OpenXmlWriter writer, bool isRtl, bool freezeFirstRow)
    {
        writer.WriteStartElement(new SheetViews());
        var view = new SheetView { WorkbookViewId = 0 };
        if (isRtl)
        {
            view.RightToLeft = true;
        }

        writer.WriteStartElement(view);
        if (freezeFirstRow)
        {
            writer.WriteElement(
                new Pane
                {
                    VerticalSplit = 1D,
                    TopLeftCell = "A2",
                    ActivePane = PaneValues.BottomLeft,
                    State = PaneStateValues.Frozen,
                }
            );
        }

        writer.WriteEndElement(); // SheetView
        writer.WriteEndElement(); // SheetViews
    }

    private static void WriteColumnsDefinition(OpenXmlWriter writer, IReadOnlyList<double> widths)
    {
        if (widths.Count == 0)
        {
            return;
        }

        writer.WriteStartElement(new Columns());
        for (var i = 0; i < widths.Count; i++)
        {
            var colIdx = (uint)(i + 1);
            writer.WriteElement(
                new Column
                {
                    Min = colIdx,
                    Max = colIdx,
                    Width = Math.Clamp(widths[i], 12.0, 56.0),
                    CustomWidth = true,
                }
            );
        }
        writer.WriteEndElement();
    }

    private static double CalculateColumnWidth(string header, DataExchangeColumnType dataType)
    {
        var baseLen = string.IsNullOrEmpty(header) ? 12 : header.Length + 6;
        var typeFloor = dataType switch
        {
            DataExchangeColumnType.Phone => 20,
            DataExchangeColumnType.Email => 26,
            DataExchangeColumnType.Date => 15,
            DataExchangeColumnType.DateTime => 21,
            DataExchangeColumnType.Decimal => 16,
            DataExchangeColumnType.Int => 14,
            DataExchangeColumnType.Json => 34,
            _ => 18,
        };
        return Math.Clamp(Math.Max(baseLen, typeFloor), 14.0, 48.0);
    }

    private static void WriteInlineTextCell(
        OpenXmlWriter writer,
        string cellRef,
        string text,
        uint styleIndex
    )
    {
        var cell = new Cell
        {
            CellReference = cellRef,
            DataType = CellValues.InlineString,
            StyleIndex = styleIndex,
        };
        writer.WriteStartElement(cell);
        writer.WriteElement(
            new InlineString(new Text(text) { Space = SpaceProcessingModeValues.Preserve })
        );
        writer.WriteEndElement();
    }

    private static void WriteNumericCell(
        OpenXmlWriter writer,
        string cellRef,
        string numericText,
        uint styleIndex
    )
    {
        var cell = new Cell
        {
            CellReference = cellRef,
            DataType = CellValues.Number,
            StyleIndex = styleIndex,
        };
        writer.WriteStartElement(cell);
        writer.WriteElement(new CellValue(numericText));
        writer.WriteEndElement();
    }

    private static void WriteTypedDataCell(
        OpenXmlWriter writer,
        string cellRef,
        string? rawValue,
        DataExchangeColumnType columnType,
        bool isZebraRow
    )
    {
        if (string.IsNullOrEmpty(rawValue))
        {
            WriteInlineTextCell(
                writer,
                cellRef,
                string.Empty,
                isZebraRow ? StyleZebraText : StyleText
            );
            return;
        }

        // Phones and formula-triggering values ALWAYS stay text / QuotePrefix (never numeric!)
        if (columnType == DataExchangeColumnType.Phone || IsSafeInternationalPhone(rawValue))
        {
            var (phoneText, phoneStyle) = ResolveXlsxInlineCellFormatting(rawValue, isZebraRow);
            WriteInlineTextCell(writer, cellRef, phoneText, phoneStyle);
            return;
        }

        if (NeedsXlsxQuotePrefix(rawValue))
        {
            WriteInlineTextCell(writer, cellRef, rawValue, StyleTextQuotePrefix);
            return;
        }

        if (
            columnType == DataExchangeColumnType.Int
            && long.TryParse(
                rawValue.Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var intVal
            )
        )
        {
            WriteNumericCell(
                writer,
                cellRef,
                intVal.ToString(CultureInfo.InvariantCulture),
                isZebraRow ? StyleZebraInt : StyleInt
            );
            return;
        }

        if (
            columnType == DataExchangeColumnType.Decimal
            && decimal.TryParse(
                rawValue.Trim(),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var decVal
            )
        )
        {
            WriteNumericCell(
                writer,
                cellRef,
                decVal.ToString(CultureInfo.InvariantCulture),
                isZebraRow ? StyleZebraDecimal : StyleDecimal
            );
            return;
        }

        if (
            columnType is DataExchangeColumnType.Date or DataExchangeColumnType.DateTime
            && DateTime.TryParse(
                rawValue.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var dtVal
            )
            && dtVal.Year is >= 1900 and <= 9999
        )
        {
            var style =
                columnType == DataExchangeColumnType.Date
                    ? (isZebraRow ? StyleZebraDate : StyleDate)
                    : (isZebraRow ? StyleZebraDateTime : StyleDateTime);
            WriteNumericCell(
                writer,
                cellRef,
                dtVal.ToOADate().ToString(CultureInfo.InvariantCulture),
                style
            );
            return;
        }

        WriteInlineTextCell(writer, cellRef, rawValue, isZebraRow ? StyleZebraText : StyleText);
    }

    private static (string Text, uint StyleIndex) ResolveXlsxInlineCellFormatting(
        string? value,
        bool isZebraRow = false
    )
    {
        if (string.IsNullOrEmpty(value))
        {
            return (string.Empty, isZebraRow ? StyleZebraText : StyleText);
        }

        if (IsSafeInternationalPhone(value))
        {
            return (value, isZebraRow ? StyleZebraText : StyleText);
        }

        if (NeedsXlsxQuotePrefix(value))
        {
            return (value, StyleTextQuotePrefix);
        }

        return (value, isZebraRow ? StyleZebraText : StyleText);
    }

    private static (string Text, uint StyleIndex) ResolveHeaderCellFormatting(string? headerText)
    {
        if (string.IsNullOrEmpty(headerText))
        {
            return (string.Empty, StyleHeader);
        }

        if (NeedsXlsxQuotePrefix(headerText))
        {
            return (headerText, StyleHeaderQuotePrefix);
        }

        return (headerText, StyleHeader);
    }

    private static bool IsSafeInternationalPhone(string value)
    {
        if (!SafeInternationalPhoneRegex.IsMatch(value))
        {
            return false;
        }

        for (var i = 1; i < value.Length; i++)
        {
            if (value[i] is '=' or '@' or '|' or '!' or ';' or ',' or '+' or '\t' or '\r' or '\n')
            {
                return false;
            }
        }

        return true;
    }

    private static bool NeedsXlsxQuotePrefix(string value)
    {
        var first = value[0];
        if (
            first
            is '\u200E'
                or '\u200F'
                or (>= '\u202A' and <= '\u202E')
                or (>= '\u2066' and <= '\u2069')
        )
        {
            return true;
        }

        return !string.Equals(CsvFormulaGuard.Neutralize(value), value, StringComparison.Ordinal);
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

    [GeneratedRegex(@"^\+[0-9][0-9 \-\.\(\)]{4,24}$", RegexOptions.CultureInvariant)]
    private static partial Regex SafePhoneRegex();

    private static string SanitizeWorksheetName(string name)
    {
        var clean = string.IsNullOrWhiteSpace(name) ? "Data" : name.Trim();
        foreach (var invalid in new[] { '\\', '/', '?', '*', '[', ']', ':' })
        {
            clean = clean.Replace(invalid, '_');
        }

        return clean.Length > 31 ? clean[..31] : clean;
    }
}
