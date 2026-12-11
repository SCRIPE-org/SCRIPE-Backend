using ClosedXML.Excel;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Application.Tests.Services;

/// <summary>
/// Verifies that custom-field stored-values XLSX workbooks rendered via DataTransfer's
/// <see cref="DocumentRenderEngine"/> keep every user-derived cell inert (zero live formulas),
/// preserve leading zeros and multiline values, and enforce deterministic headers.
/// </summary>
public sealed class ValueExportWriterTests
{
    private readonly DocumentRenderEngine _renderer = new(
        new QuestPdfDocumentRenderer(),
        new SpreadsheetStreamEngine()
    );

    private static CustomFieldValueExportRow Row(
        string entityTypeKey = "hrms.staff-member",
        string recordLabel = "Ahmed Hassan",
        string recordId = "enc-record-1",
        string fieldKey = "jersey_size",
        string fieldId = "enc-field-1",
        string labelEn = "Jersey size",
        string? labelAr = null,
        string valueType = "Text",
        string sensitivity = "Confidential",
        string value = "Large"
    ) =>
        new(
            entityTypeKey,
            recordLabel,
            recordId,
            fieldKey,
            fieldId,
            labelEn,
            labelAr,
            valueType,
            sensitivity,
            value
        );

    private async Task<byte[]> BuildWorkbookAsync(params CustomFieldValueExportRow[] rows)
    {
        var model = CustomFieldsReportModelBuilder.BuildValuesModel(
            rows,
            entityTypeKey: "hrms.staff-member",
            locale: "en",
            actorDisplay: "test-admin",
            format: CoreDocumentFormat.Xlsx
        );
        var rendered = await _renderer.RenderReportAsync(
            model,
            DocumentBrandContext.CreateScripeDefault(),
            CoreDocumentFormat.Xlsx,
            CancellationToken.None
        );
        return rendered.Content;
    }

    private static IXLWorksheet ReopenDataSheet(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var workbook = new XLWorkbook(stream);
        return workbook.Worksheet(2);
    }

    private static IXLCell CellInFirstDataRow(byte[] bytes, string header)
    {
        var sheet = ReopenDataSheet(bytes);
        var column = Array.IndexOf(CustomFieldsReportModelBuilder.ValueHeaders, header) + 1;
        column.Should().BeGreaterThan(0, $"header '{header}' must exist");
        return sheet.Cell(2, column);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("@SUM(A1)")]
    [InlineData("-2+3")]
    [InlineData("+1+1")]
    [InlineData("\t=1+1")]
    [InlineData("\r=1+1")]
    public async Task AFormulaPayloadInAStoredValue_ShouldLandAsInertText(string payload)
    {
        var bytes = await BuildWorkbookAsync(Row(value: payload));
        var cell = CellInFirstDataRow(bytes, "Value");

        cell.HasFormula.Should().BeFalse("a stored value must never become a live formula");
        cell.DataType.Should().Be(XLDataType.Text);
    }

    [Theory]
    [InlineData("Entity type")]
    [InlineData("Record")]
    [InlineData("Record ID")]
    [InlineData("Field key")]
    [InlineData("Field ID")]
    [InlineData("Label (EN)")]
    [InlineData("Label (AR)")]
    [InlineData("Value type")]
    [InlineData("Sensitivity")]
    [InlineData("Value")]
    public async Task EveryColumn_ShouldBeInert(string header)
    {
        const string payload = "=1+1";
        var bytes = await BuildWorkbookAsync(
            Row(
                entityTypeKey: payload,
                recordLabel: payload,
                recordId: payload,
                fieldKey: payload,
                fieldId: payload,
                labelEn: payload,
                labelAr: payload,
                valueType: payload,
                sensitivity: payload,
                value: payload
            )
        );

        var cell = CellInFirstDataRow(bytes, header);
        cell.HasFormula.Should().BeFalse();
        cell.DataType.Should().Be(XLDataType.Text);
    }

    [Fact]
    public async Task NoCellAnywhereInTheWorkbook_ShouldCarryAFormula()
    {
        var bytes = await BuildWorkbookAsync(
            Row(
                entityTypeKey: "=1+1",
                recordLabel: "@SUM(A1)",
                recordId: "-2+3",
                fieldKey: "+1+1",
                fieldId: "=A1&A2",
                labelEn: "\t=1+1",
                labelAr: "\r=1+1",
                valueType: "=1+1",
                sensitivity: "=1+1",
                value: "=cmd|' /c calc'!A1"
            )
        );

        using var stream = new MemoryStream(bytes);
        using var wb = new XLWorkbook(stream);
        foreach (var ws in wb.Worksheets)
        {
            ws.CellsUsed(c => c.HasFormula).Should().BeEmpty();
        }
    }

    [Fact]
    public async Task ANumericLookingValue_ShouldStayText_NotBecomeANumber()
    {
        var bytes = await BuildWorkbookAsync(Row(value: "0012"));
        var cell = CellInFirstDataRow(bytes, "Value");
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString().Should().Be("0012");
    }

    [Fact]
    public async Task ADateLookingValue_ShouldStayText()
    {
        var bytes = await BuildWorkbookAsync(Row(value: "3-4"));
        CellInFirstDataRow(bytes, "Value").DataType.Should().Be(XLDataType.Text);
    }

    [Fact]
    public async Task AMultiSelectStyleValue_ShouldSurviveIntact()
    {
        var bytes = await BuildWorkbookAsync(Row(value: "Football\nBasketball\nSwimming"));
        CellInFirstDataRow(bytes, "Value")
            .GetString()
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Should()
            .Be("Football\nBasketball\nSwimming");
    }

    [Fact]
    public async Task TheHeaderRow_ShouldMatchTheDeclaredHeaders()
    {
        var sheet = ReopenDataSheet(await BuildWorkbookAsync(Row()));
        for (var i = 0; i < CustomFieldsReportModelBuilder.ValueHeaders.Length; i++)
        {
            sheet
                .Cell(1, i + 1)
                .GetString()
                .Should()
                .Be(CustomFieldsReportModelBuilder.ValueHeaders[i]);
        }
    }

    [Fact]
    public async Task AnEmptyExport_ShouldStillProduceAValidWorkbookWithHeaders()
    {
        var bytes = await BuildWorkbookAsync();
        var sheet = ReopenDataSheet(bytes);
        sheet.Cell(1, 1).GetString().Should().Be("Entity type");
        sheet.Cell(2, 1).GetString().Should().BeEmpty();
    }

    [Fact]
    public async Task EveryRow_ShouldBeWritten()
    {
        var bytes = await BuildWorkbookAsync(
            Row(fieldKey: "a"),
            Row(fieldKey: "b"),
            Row(fieldKey: "c")
        );
        var sheet = ReopenDataSheet(bytes);
        sheet.Cell(2, 4).GetString().Should().Be("a");
        sheet.Cell(3, 4).GetString().Should().Be("b");
        sheet.Cell(4, 4).GetString().Should().Be("c");
    }
}
