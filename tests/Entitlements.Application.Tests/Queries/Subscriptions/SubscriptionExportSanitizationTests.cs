using System.Text;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Domain.Enums;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Services;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Entitlements.Application.Tests.Queries.Subscriptions;

/// <summary>
/// Regression tests proving subscription CSV and Excel exports normalize currency labels,
/// strip CRLF/Unicode line breaks from metadata, and apply formula neutralization
/// consistently across Executive Summary, Breakdown, and Subscriptions sheets.
/// </summary>
public sealed class SubscriptionExportSanitizationTests
{
    [Fact]
    public async Task ExportSubscriptionsQueryHandler_ShouldNormalizeInvalidDisplayCurrencyToUsd()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetCommercialSubscriptionsPagedAsync(
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<DateTime?>(),
                Arg.Any<int?>(),
                1,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = Guid.NewGuid(),
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Monthly,
                    Currency = Currency.USD,
                    TotalAmount = 99m,
                    TotalAmountUsd = 99m,
                    ExchangeRateToUsd = 1m,
                    BaseAmount = 99m,
                    AdjustmentAmount = 0m,
                    StartDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                },
            ]);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        tenantResolver
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, TenantBasicInfo>());

        ReportDocumentRequest? captured = null;
        var docService = Substitute.For<IDocumentGenerationService>();
        docService
            .GenerateReportDocumentAsync(
                Arg.Do<ReportDocumentRequest>(r => captured = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new GeneratedDocumentFile(Array.Empty<byte>(), "text/csv", "subs.csv")
                )
            );

        var caller = FakeCurrentUser.SystemProtectedAdmin();
        var exchangeService = Substitute.For<ICurrencyExchangeService>();
        var handler = new ExportSubscriptionsQueryHandler(
            repo,
            tenantResolver,
            docService,
            caller,
            exchangeService
        );

        var result = await handler.Handle(
            new ExportSubscriptionsQuery(
                Format: "csv",
                StatusFilter: "Active\r\n=CMD|'/C calc'!A0",
                TypeFilter: "Monthly\n+1+1",
                DisplayCurrency: "USD\r\n=CMD|'/C calc'!A0",
                EditionFilter: "Pro\u2028=2+2"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!
            .Model.AppliedFilters!.Any(f => f.Key == "Display Currency" && f.Value == "USD")
            .Should()
            .BeTrue();
        captured.Model.Subtitle.Should().Contain("USD");
        captured.Model.Subtitle.Should().NotContain("\r");
        captured.Model.Subtitle.Should().NotContain("\n");
    }

    [Fact]
    public async Task GenerateCsvAsync_ShouldPreventCrlfAndUnicodeLineBreakInjection()
    {
        var engine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new SpreadsheetStreamEngine()
        );
        var brand = DocumentBrandContext.CreateScripeDefault("en");

        var data = new SubscriptionExportData
        {
            GeneratedAt = new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc),
            GeneratedBy = "admin\r\n=CMD|'/C calc'!A0",
            DisplayCurrency = "USD",
            FilterStatus = "Active\r\n+CMD|'/C calc'!A0",
            FilterType = "Monthly\r@SUM(1,1)",
            FilterEdition = "Pro\u2028=HYPERLINK(\"https://evil.example\")",
            TotalSubscriptions = 1,
            ActiveCount = 1,
            TotalMRR = 100m,
            TotalRevenue = 100m,
            NetRevenue = 100m,
            StatusDistribution = [new StatusDistribution("Active", 1, 100.0)],
            TypeDistribution = [new TypeDistribution("Monthly", 1, 100.0)],
            CurrencyDistribution = [new CurrencyDistribution("USD", 1, 100m)],
            EditionDistribution = [new EditionDistribution("Pro", 1, 100m)],
            Rows =
            [
                new SubscriptionExportRow(
                    Index: 1,
                    TenantName: "=Tenant()",
                    EditionName: "+Edition",
                    Status: "Active",
                    Type: "Monthly",
                    Currency: "USD",
                    TotalAmount: 100m,
                    TotalAmountUsd: 100m,
                    ExchangeRateToUsd: 1m,
                    BaseAmount: 100m,
                    AdjustmentAmount: 0m,
                    PromotionName: null,
                    PromotionDiscount: 0m,
                    StartDate: new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
                    EndDate: null,
                    IsDowngraded: false,
                    ExpiryBehavior: "AutoRenew",
                    CreatedAt: new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
                    DaysUntilExpiry: null,
                    RefundType: null,
                    RefundAmount: null,
                    RefundedAt: null
                ),
            ],
        };

        var model = EntitlementsReportModelBuilder.BuildSubscriptionsReportModel(
            data,
            "en",
            forTabularExport: true
        );
        var file = await engine.RenderReportAsync(model, brand, CoreDocumentFormat.Csv);
        file.Content.Take(3).Should().Equal(Encoding.UTF8.GetPreamble());

        var text = Encoding.UTF8.GetString(file.Content, 3, file.Content.Length - 3);
        text.Should().Contain("'=Tenant()");
        text.Should().Contain("'+Edition");
        text.Should().NotContain("\u2028");
        text.Should().NotContain("\u2029");
        text.Should().NotContain("\u0085");
    }

    [Fact]
    public async Task GenerateExcelAsync_ShouldNeutralizeFormulasInSummaryBreakdownsAndDataHeaders()
    {
        var engine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new SpreadsheetStreamEngine()
        );
        var brand = DocumentBrandContext.CreateScripeDefault("en");

        var data = new SubscriptionExportData
        {
            GeneratedAt = new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc),
            GeneratedBy = "=CMD|'/C calc'!A0",
            DisplayCurrency = "=1+1",
            FilterStatus = "@SUM(1,1)",
            FilterEdition = "+2+2",
            TotalSubscriptions = 1,
            ActiveCount = 1,
            TotalMRR = 100m,
            TotalRevenue = 100m,
            NetRevenue = 100m,
            StatusDistribution = [new StatusDistribution("Active", 1, 100.0)],
            TypeDistribution = [new TypeDistribution("Monthly", 1, 100.0)],
            CurrencyDistribution = [new CurrencyDistribution("-1+1", 1, 100m)],
            EditionDistribution =
            [
                new EditionDistribution("=HYPERLINK(\"https://evil.example\")", 1, 100m),
            ],
            Rows =
            [
                new SubscriptionExportRow(
                    Index: 1,
                    TenantName: "=Tenant()",
                    EditionName: "+Edition",
                    Status: "Active",
                    Type: "Monthly",
                    Currency: "USD",
                    TotalAmount: 100m,
                    TotalAmountUsd: 100m,
                    ExchangeRateToUsd: 1m,
                    BaseAmount: 100m,
                    AdjustmentAmount: 0m,
                    PromotionName: "=PROMO()",
                    PromotionDiscount: 0m,
                    StartDate: new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
                    EndDate: null,
                    IsDowngraded: false,
                    ExpiryBehavior: "AutoRenew",
                    CreatedAt: new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
                    DaysUntilExpiry: null,
                    RefundType: null,
                    RefundAmount: null,
                    RefundedAt: null
                ),
            ],
        };

        var model = EntitlementsReportModelBuilder.BuildSubscriptionsReportModel(
            data,
            "en",
            forTabularExport: false
        );
        var file = await engine.RenderReportAsync(model, brand, CoreDocumentFormat.Xlsx);

        using (var ms = new MemoryStream(file.Content))
        using (var doc = SpreadsheetDocument.Open(ms, isEditable: false))
        {
            new OpenXmlValidator().Validate(doc).Should().BeEmpty();
        }

        using var wb = new XLWorkbook(new MemoryStream(file.Content));

        static void AssertNeutralizedText(IXLWorksheet sheet, string rawText)
        {
            var matching = sheet
                .CellsUsed()
                .Where(c => c.GetString() == rawText || c.GetString() == "'" + rawText)
                .ToList();
            matching
                .Should()
                .NotBeEmpty($"expected neutralized text '{rawText}' in sheet '{sheet.Name}'");
            foreach (var cell in matching)
            {
                cell.HasFormula.Should().BeFalse();
                cell.Style.IncludeQuotePrefix.Should().BeTrue();
            }
        }

        var summarySheet = wb.Worksheet("Executive Summary");
        AssertNeutralizedText(summarySheet, "=CMD|'/C calc'!A0");
        AssertNeutralizedText(summarySheet, "=1+1");
        AssertNeutralizedText(summarySheet, "@SUM(1,1)");
        AssertNeutralizedText(summarySheet, "+2+2");

        var editionSheet = wb.Worksheet("Edition Breakdown");
        AssertNeutralizedText(editionSheet, "=HYPERLINK(\"https://evil.example\")");

        var dataSheet = wb.Worksheet("Subscriptions");
        dataSheet.Cell(1, 7).GetString().Should().Be("Amount (=1+1)");
        dataSheet.Cell(1, 7).HasFormula.Should().BeFalse();

        foreach (
            var (col, expectedRaw) in new[] { (2, "=Tenant()"), (3, "+Edition"), (10, "=PROMO()") }
        )
        {
            var cell = dataSheet.Cell(2, col);
            cell.HasFormula.Should().BeFalse();
            cell.Style.IncludeQuotePrefix.Should().BeTrue();
            cell.GetString().Should().Be(expectedRaw);
        }
    }
}
