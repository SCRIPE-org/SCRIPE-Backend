using System.Text;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;

namespace Core.Application.Tests.DataExchange;

/// <summary>
/// Regression tests verifying CWE-1236 formula-guard distinction between CSV/TSV (literal apostrophe)
/// and XLSX (native QuotePrefix style on genuine formula triggers, clean @ Text on E.164 international
/// phone numbers), OpenXML schema validity, and internal transient key filtering.
/// </summary>
public sealed class SpreadsheetStreamEnginePhoneAndFormulaTests
{
    private readonly SpreadsheetStreamEngine _engine = new();

    private static async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ToAsyncRows(
        params IReadOnlyDictionary<string, string?>[] rows
    )
    {
        foreach (var row in rows)
        {
            await Task.Yield();
            yield return row;
        }
    }

    private static DataExchangeColumnDescriptor TextCol(
        string key,
        string displayAr,
        DataExchangeColumnType type = DataExchangeColumnType.String
    ) => new(key, key, displayAr, type);

    [Theory]
    [InlineData("+201001234567")]
    [InlineData("+1 (555) 123-4567")]
    [InlineData("+44-20-7946-0958")]
    [InlineData("+966 50 123 4567")]
    public async Task WriteDataWorkbookAsync_Xlsx_InternationalE164Phones_WritesCleanTextWithoutApostropheAndValidatesOpenXml(
        string phone
    )
    {
        var columns = new[]
        {
            TextCol("FullName", "الاسم الكامل"),
            TextCol("Phone", "رقم الهاتف", DataExchangeColumnType.Phone),
        };
        var rows = ToAsyncRows(
            new Dictionary<string, string?>
            {
                ["FullName"] = "أحمد محمد / Omar Salah",
                ["Phone"] = phone,
            }
        );

        using var ms = new MemoryStream();
        await _engine.WriteDataWorkbookAsync(
            ms,
            SpreadsheetFormat.Xlsx,
            "Contacts",
            columns,
            rows,
            includeArabicHeaders: false
        );

        ms.Position = 0;
        using (var doc = SpreadsheetDocument.Open(ms, isEditable: false))
        {
            var validator = new OpenXmlValidator();
            var errors = validator.Validate(doc).ToList();
            errors.Should().BeEmpty("generated .xlsx must be 100% OpenXML schema-valid");
            doc.WorkbookPart!.WorksheetParts.SelectMany(w => w.Worksheet.Descendants<CellFormula>())
                .Should()
                .BeEmpty();
        }

        ms.Position = 0;
        using (var wb = new XLWorkbook(ms))
        {
            var ws = wb.Worksheet("Contacts");
            var phoneCell = ws.Cell(2, 2);
            phoneCell.GetString().Should().Be(phone);
            phoneCell.HasFormula.Should().BeFalse();
            phoneCell.Style.NumberFormat.NumberFormatId.Should().Be(49);
            phoneCell.Style.IncludeQuotePrefix.Should().BeFalse();
        }

        ms.Position = 0;
        var parsedRows = new List<SpreadsheetRow>();
        await foreach (var r in _engine.ReadRowsAsync(ms, "contacts.xlsx", "Contacts"))
            parsedRows.Add(r);

        parsedRows.Should().ContainSingle();
        parsedRows[0].Cells["Phone"].Should().Be(phone);
        parsedRows[0].Cells["FullName"].Should().Be("أحمد محمد / Omar Salah");
    }

    [Theory]
    [InlineData("=SUM(A1:A2)")]
    [InlineData("@cmd|' /C calc'!A0")]
    [InlineData("+cmd|'/C calc'!A0")]
    [InlineData("+1+1")]
    [InlineData("-1+1")]
    [InlineData("\t1+1")]
    [InlineData("\r=1+1")]
    [InlineData("  =HYPERLINK(\"https://evil.example\")")]
    [InlineData("\u202E=1+1")]
    public async Task WriteDataWorkbookAsync_Xlsx_FormulaTriggers_UsesHiddenQuotePrefixWithoutLiteralApostropheOrFormulaTags(
        string payload
    )
    {
        var columns = new[] { TextCol("=1+1", "=1+1"), TextCol("Payload", "الحمولة") };
        var rows = ToAsyncRows(
            new Dictionary<string, string?> { ["=1+1"] = "ok", ["Payload"] = payload }
        );

        using var ms = new MemoryStream();
        await _engine.WriteDataWorkbookAsync(
            ms,
            SpreadsheetFormat.Xlsx,
            "Audit",
            columns,
            rows,
            includeArabicHeaders: false
        );

        ms.Position = 0;
        using (var doc = SpreadsheetDocument.Open(ms, isEditable: false))
        {
            var validator = new OpenXmlValidator();
            var errors = validator.Validate(doc).ToList();
            errors.Should().BeEmpty();
            doc.WorkbookPart!.WorksheetParts.SelectMany(w => w.Worksheet.Descendants<CellFormula>())
                .Should()
                .BeEmpty();
        }

        ms.Position = 0;
        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheet("Audit");

        var headerCell = ws.Cell(1, 1);
        headerCell.GetString().Should().Be("=1+1");
        headerCell.HasFormula.Should().BeFalse();
        headerCell.Style.IncludeQuotePrefix.Should().BeTrue();
        headerCell.Style.NumberFormat.NumberFormatId.Should().Be(49);

        var payloadCell = ws.Cell(2, 2);
        payloadCell.HasFormula.Should().BeFalse();
        payloadCell.Style.IncludeQuotePrefix.Should().BeTrue();
        payloadCell.Style.NumberFormat.NumberFormatId.Should().Be(49);
        payloadCell.GetString().Should().NotStartWith("'");
        // XML 1.0 normalizes standalone '\r' to '\n' and ClosedXML normalizes '\n' to Environment.NewLine on Windows.
        payloadCell
            .GetString()
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Should()
            .Be(payload.Replace("\r", "\n", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(SpreadsheetFormat.Csv)]
    [InlineData(SpreadsheetFormat.Tsv)]
    public async Task WriteDataWorkbookAsync_CsvAndTsv_StillAppliesCsvFormulaGuardNeutralize(
        SpreadsheetFormat format
    )
    {
        var columns = new[]
        {
            TextCol("Phone", "الهاتف", DataExchangeColumnType.Phone),
            TextCol("Formula", "معادلة"),
        };
        var rows = ToAsyncRows(
            new Dictionary<string, string?>
            {
                ["Phone"] = "+201001234567",
                ["Formula"] = "=SUM(A1:A2)",
            }
        );

        using var ms = new MemoryStream();
        await _engine.WriteDataWorkbookAsync(
            ms,
            format,
            "Contacts",
            columns,
            rows,
            includeArabicHeaders: false
        );

        var text = Encoding.UTF8.GetString(ms.ToArray());
        text.Should().Contain("'+201001234567");
        text.Should().Contain("'=SUM(A1:A2)");
    }

    [Theory]
    [InlineData(SpreadsheetFormat.Xlsx)]
    [InlineData(SpreadsheetFormat.Csv)]
    public async Task WriteDataWorkbookAsync_IgnoresInternalTransientColumns(
        SpreadsheetFormat format
    )
    {
        var leakedGuid = Guid.NewGuid().ToString();
        var columns = new[]
        {
            TextCol("__scripe_internal_entity_id", "InternalId"),
            TextCol("FullName", "الاسم"),
        };
        var rows = ToAsyncRows(
            new Dictionary<string, string?>
            {
                ["__scripe_internal_entity_id"] = leakedGuid,
                ["FullName"] = "Tariq Mansour",
            }
        );

        using var ms = new MemoryStream();
        await _engine.WriteDataWorkbookAsync(
            ms,
            format,
            "Data",
            columns,
            rows,
            includeArabicHeaders: false
        );

        ms.Position = 0;
        var inspected = await _engine.ValidateAndInspectAsync(
            ms,
            format == SpreadsheetFormat.Xlsx ? "out.xlsx" : "out.csv"
        );
        inspected.Sheets[0].Headers.Should().BeEquivalentTo(["FullName"]);

        if (format == SpreadsheetFormat.Csv)
        {
            var csv = Encoding.UTF8.GetString(ms.ToArray());
            csv.Should().NotContain("__scripe_internal_entity_id");
            csv.Should().NotContain(leakedGuid);
        }
        else
        {
            ms.Position = 0;
            using var wb = new XLWorkbook(ms);
            var ws = wb.Worksheet("Data");
            ws.Cell(1, 1).GetString().Should().Be("FullName");
            ws.Cell(2, 1).GetString().Should().Be("Tariq Mansour");
            ws.CellsUsed().Select(c => c.GetString()).Should().NotContain(leakedGuid);
        }
    }
}
