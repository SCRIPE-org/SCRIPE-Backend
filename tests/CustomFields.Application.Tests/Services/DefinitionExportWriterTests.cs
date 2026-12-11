using ClosedXML.Excel;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using CustomFields.Application.Services;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Application.Tests.Services;

/// <summary>
/// Verifies that custom-field definitions XLSX workbooks rendered via DataTransfer's
/// <see cref="DocumentRenderEngine"/> keep every user-derived string inert (zero live formulas),
/// preserve multiline options and leading zeros, and enforce deterministic headers.
/// </summary>
public sealed class DefinitionExportWriterTests
{
    private readonly DocumentRenderEngine _renderer = new(
        new QuestPdfDocumentRenderer(),
        new SpreadsheetStreamEngine()
    );

    private static CustomField Field(
        string key = "jersey_size",
        string labelEn = "Jersey size",
        string? labelAr = null,
        string? options = null,
        string? placeholderEn = null,
        string? validatorParam = null,
        Guid? tenantId = null,
        CustomFieldValueType type = CustomFieldValueType.Text
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "staff",
            Key = key,
            LabelEn = labelEn,
            LabelAr = labelAr,
            PlaceholderEn = placeholderEn,
            ValueType = type,
            Options = options,
            ValidatorParam = validatorParam,
            SortOrder = 3,
            IsRequired = true,
            IsActive = true,
            Sensitivity = FieldSensitivity.Confidential,
            IsExportable = false,
            CreatedAt = new DateTime(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc),
        };

    private async Task<byte[]> BuildWorkbookAsync(params CustomField[] definitions)
    {
        var model = CustomFieldsReportModelBuilder.BuildDefinitionsModel(
            definitions,
            entityTypeKey: null,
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
        var column = Array.IndexOf(CustomFieldsReportModelBuilder.DefinitionHeaders, header) + 1;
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
    public async Task AFormulaPayloadInALabel_ShouldLandAsInertText(string payload)
    {
        var bytes = await BuildWorkbookAsync(Field(labelEn: payload));
        var cell = CellInFirstDataRow(bytes, "Label (EN)");

        cell.HasFormula.Should().BeFalse("a stored label must never become a live formula");
        cell.DataType.Should().Be(XLDataType.Text);
    }

    [Theory]
    [InlineData("Key")]
    [InlineData("Label (EN)")]
    [InlineData("Label (AR)")]
    [InlineData("Options (EN)")]
    [InlineData("Placeholder (EN)")]
    [InlineData("Validator parameter")]
    public async Task EveryUserDerivedColumn_ShouldBeInert(string header)
    {
        const string payload = "=1+1";
        var bytes = await BuildWorkbookAsync(
            Field(
                key: payload,
                labelEn: payload,
                labelAr: payload,
                options: payload,
                placeholderEn: payload,
                validatorParam: payload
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
            Field(
                key: "=1+1",
                labelEn: "@SUM(A1)",
                labelAr: "-2+3",
                options: "+1+1",
                placeholderEn: "=A1&A2",
                validatorParam: "\t=1+1"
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
    public async Task AMultilineOptionList_ShouldSurviveIntact()
    {
        var bytes = await BuildWorkbookAsync(Field(options: "Small\nMedium\nLarge"));
        CellInFirstDataRow(bytes, "Options (EN)")
            .GetString()
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Should()
            .Be("Small\nMedium\nLarge");
    }

    [Fact]
    public async Task ANumericLookingString_ShouldStayText_NotBecomeANumber()
    {
        var bytes = await BuildWorkbookAsync(Field(labelEn: "0012"));
        var cell = CellInFirstDataRow(bytes, "Label (EN)");
        cell.DataType.Should().Be(XLDataType.Text);
        cell.GetString().Should().Be("0012");
    }

    [Fact]
    public async Task ADateLookingString_ShouldStayText()
    {
        var bytes = await BuildWorkbookAsync(Field(labelEn: "3-4"));
        CellInFirstDataRow(bytes, "Label (EN)").DataType.Should().Be(XLDataType.Text);
    }

    [Fact]
    public async Task TheHeaderRow_ShouldMatchTheDeclaredHeaders()
    {
        var sheet = ReopenDataSheet(await BuildWorkbookAsync(Field()));

        for (var i = 0; i < CustomFieldsReportModelBuilder.DefinitionHeaders.Length; i++)
        {
            sheet
                .Cell(1, i + 1)
                .GetString()
                .Should()
                .Be(CustomFieldsReportModelBuilder.DefinitionHeaders[i]);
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
    public async Task SortOrder_ShouldBeWrittenAsANumber_SoASpreadsheetCanSortIt()
    {
        var bytes = await BuildWorkbookAsync(Field());
        var cell = CellInFirstDataRow(bytes, "Sort order");
        cell.DataType.Should().Be(XLDataType.Number);
        cell.GetDouble().Should().Be(3);
    }

    [Fact]
    public async Task BooleansShouldBeWords_NotLocaleDependentBooleans()
    {
        var bytes = await BuildWorkbookAsync(Field());
        CellInFirstDataRow(bytes, "Required").GetString().Should().Be("Yes");
        CellInFirstDataRow(bytes, "Included in exports").GetString().Should().Be("No");
    }

    [Fact]
    public async Task IsExportableFalse_ShouldStillAppearInTheExport()
    {
        var bytes = await BuildWorkbookAsync(Field());
        CellInFirstDataRow(bytes, "Key").GetString().Should().Be("jersey_size");
    }

    [Fact]
    public async Task Sensitivity_ShouldBeReported()
    {
        var bytes = await BuildWorkbookAsync(Field());
        CellInFirstDataRow(bytes, "Sensitivity").GetString().Should().Be("Confidential");
    }

    [Theory]
    [InlineData(null, "Platform")]
    [InlineData("11111111-1111-1111-1111-111111111111", "Organisation")]
    public async Task Scope_ShouldSayPlatformOrOrganisation_NotATenantId(
        string? tenantId,
        string expected
    )
    {
        var bytes = await BuildWorkbookAsync(
            Field(tenantId: tenantId is null ? null : Guid.Parse(tenantId))
        );
        CellInFirstDataRow(bytes, "Scope").GetString().Should().Be(expected);
    }

    [Fact]
    public async Task EveryRow_ShouldBeWritten()
    {
        var bytes = await BuildWorkbookAsync(Field(key: "a"), Field(key: "b"), Field(key: "c"));
        var sheet = ReopenDataSheet(bytes);
        sheet.Cell(2, 2).GetString().Should().Be("a");
        sheet.Cell(3, 2).GetString().Should().Be("b");
        sheet.Cell(4, 2).GetString().Should().Be("c");
    }
}
