using System.Text;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Entitlements.Application.DTOs;
using Entitlements.Infrastructure.Services;

namespace Entitlements.Application.Tests;

public sealed class AnalyticsExportSecurityTests
{
    [Fact]
    public async Task GenerateExcelAndCsv_NeutralizeFormulaPayloadsAndStripLineBreaks()
    {
        var service = new AnalyticsExportService();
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

        var xlsxBytes = await service.GenerateExcelAsync(data);
        using var wb = new XLWorkbook(new MemoryStream(xlsxBytes));

        var overview = wb.Worksheet("Overview");
        var overviewBy = overview.Cell(5, 3);
        overviewBy.HasFormula.Should().BeFalse();
        overviewBy.Style.IncludeQuotePrefix.Should().BeTrue();
        overviewBy.GetString().Should().NotContain("\r");
        overviewBy.GetString().Should().NotContain("\n");

        var overviewCurrency = overview.Cell(6, 3);
        overviewCurrency.HasFormula.Should().BeFalse();
        overviewCurrency.Style.IncludeQuotePrefix.Should().BeTrue();
        overviewCurrency.GetString().Should().NotContain("\r");
        overviewCurrency.GetString().Should().NotContain("\n");

        var health = wb.Worksheet("Health Scores");
        health.Cell(2, 1).HasFormula.Should().BeFalse();
        health.Cell(2, 1).Style.IncludeQuotePrefix.Should().BeTrue();
        health.Cell(2, 3).HasFormula.Should().BeFalse();
        health.Cell(2, 3).Style.IncludeQuotePrefix.Should().BeTrue();

        var csvBytes = await service.GenerateCsvAsync(data);
        var csv = Encoding.UTF8.GetString(csvBytes);
        csv.Should().Contain("# By:           '=cmd|'/C calc'!A0  =SUM(1,2)");
        csv.Should().Contain("# Currency:     '+EGP =1+1");
        csv.Should().NotContain("\n=SUM(1,2)");
        csv.Should().NotContain("\r=1+1");
    }
}
