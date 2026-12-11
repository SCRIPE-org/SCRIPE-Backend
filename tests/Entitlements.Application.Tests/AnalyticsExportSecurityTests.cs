using System.Text;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Services;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Entitlements.Application.DTOs;
using Entitlements.Application.Services;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Application.Tests;

public sealed class AnalyticsExportSecurityTests
{
    [Fact]
    public async Task GenerateExcelAndCsv_NeutralizeFormulaPayloadsAndStripLineBreaks()
    {
        var engine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new SpreadsheetStreamEngine()
        );
        var brand = DocumentBrandContext.CreateScripeDefault("en");

        var data = new AnalyticsExportData
        {
            GeneratedAt = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc),
            GeneratedBy = "=cmd|'/C calc'!A0\r\n=SUM(1,2)",
            Currency = "+EGP\r=1+1",
            PeriodFrom = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            PeriodTo = new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc),
            CurrentMrr = 1000m,
            CurrentArr = 12000m,
            HealthScores =
            [
                new TenantHealthScoreResponse
                {
                    TenantName = "@SUM(1+1)*cmd",
                    HealthScore = 88m,
                    RiskLevel = "-AtRisk",
                    CurrentMrr = 1000m,
                },
            ],
        };

        var xlsxModel = EntitlementsReportModelBuilder.BuildAnalyticsReportModel(
            data,
            "en",
            forTabularExport: false
        );
        var xlsxFile = await engine.RenderReportAsync(xlsxModel, brand, CoreDocumentFormat.Xlsx);

        using (var ms = new MemoryStream(xlsxFile.Content))
        using (var doc = SpreadsheetDocument.Open(ms, isEditable: false))
        {
            new OpenXmlValidator().Validate(doc).Should().BeEmpty();
        }

        using (var wb = new XLWorkbook(new MemoryStream(xlsxFile.Content)))
        {
            var summary = wb.Worksheet("Executive Summary");
            var byCell = summary
                .CellsUsed()
                .First(c => c.GetString().Contains("cmd|'/C calc'", StringComparison.Ordinal));
            byCell.HasFormula.Should().BeFalse();
            byCell.Style.IncludeQuotePrefix.Should().BeTrue();
            byCell.GetString().Should().NotContain("\r");
            byCell.GetString().Should().NotContain("\n");

            var health = wb.Worksheet("Health Scores");
            var tenantCell = health.Cell(2, 1);
            tenantCell.HasFormula.Should().BeFalse();
            tenantCell.Style.IncludeQuotePrefix.Should().BeTrue();
            var riskCell = health.Cell(2, 3);
            riskCell.HasFormula.Should().BeFalse();
            riskCell.Style.IncludeQuotePrefix.Should().BeTrue();
        }

        var csvModel = EntitlementsReportModelBuilder.BuildAnalyticsReportModel(
            data,
            "en",
            forTabularExport: true
        );
        var csvFile = await engine.RenderReportAsync(csvModel, brand, CoreDocumentFormat.Csv);
        var csv = Encoding.UTF8.GetString(csvFile.Content);
        csv.Should().Contain("'@SUM(1+1)*cmd");
        csv.Should().Contain("'-AtRisk");
        csv.Should().NotContain("\n=SUM(1,2)");
        csv.Should().NotContain("\r=1+1");
    }
}
