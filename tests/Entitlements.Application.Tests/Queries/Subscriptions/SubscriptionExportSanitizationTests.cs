using System.Text;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using NSubstitute;
using TestCommon.Authorization;

namespace Entitlements.Application.Tests.Queries.Subscriptions;

/// <summary>
/// Regression tests proving subscription CSV and Excel exports normalize currency labels,
/// strip CRLF/Unicode line breaks from CSV metadata headers, and apply formula neutralization
/// consistently across Cover, Analytics distribution tables, and Data sheet headers.
/// </summary>
public sealed class SubscriptionExportSanitizationTests
{
    [Fact]
    public async Task ExportSubscriptionsQueryHandler_ShouldNormalizeInvalidDisplayCurrencyToUsd()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetAllSubscriptionsAsync(Arg.Any<CancellationToken>())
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

        SubscriptionExportData? captured = null;
        var exportService = Substitute.For<ISubscriptionExportService>();
        exportService
            .GenerateCsvAsync(
                Arg.Do<SubscriptionExportData>(d => captured = d),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(Array.Empty<byte>()));

        var caller = FakeCurrentUser.SystemProtectedAdmin();
        var exchangeService = Substitute.For<ICurrencyExchangeService>();
        var handler = new ExportSubscriptionsQueryHandler(
            repo,
            tenantResolver,
            exportService,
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
        captured!.DisplayCurrency.Should().Be("USD");
    }

    [Fact]
    public async Task GenerateCsvAsync_ShouldPreventCrlfAndUnicodeLineBreakCommentBreakout()
    {
        var sut = new SubscriptionExportService();
        var data = new SubscriptionExportData
        {
            GeneratedAt = new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc),
            GeneratedBy = "admin\r\n=CMD|'/C calc'!A0",
            DisplayCurrency = "USD\n=2+2",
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
            CurrencyDistribution = [new CurrencyDistribution("USD\n=9+9", 1, 100m)],
            EditionDistribution = [new EditionDistribution("Pro\r\n=3+3", 1, 100m)],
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

        var bytes = await sut.GenerateCsvAsync(data, CancellationToken.None);
        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        var lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries);

        var headerLineIndex = Array.FindIndex(
            lines,
            l => l.StartsWith("#,Tenant,", StringComparison.Ordinal)
        );
        headerLineIndex.Should().BeGreaterThan(0);

        // Every line preceding the tabular CSV header must remain a '#' comment line
        for (var i = 0; i < headerLineIndex; i++)
        {
            lines[i].Should().StartWith("#");
            lines[i].Should().NotContain("\u2028");
            lines[i].Should().NotContain("\u2029");
            lines[i].Should().NotContain("\u0085");
        }

        var dataRow = lines[headerLineIndex + 1];
        dataRow.Should().Contain("'=Tenant()");
        dataRow.Should().Contain("'+Edition");
    }

    [Fact]
    public async Task GenerateExcelAsync_ShouldNeutralizeFormulasInCoverAnalyticsTablesAndDataHeaders()
    {
        var sut = new SubscriptionExportService();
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

        var bytes = await sut.GenerateExcelAsync(data, CancellationToken.None);
        using var wb = new XLWorkbook(new MemoryStream(bytes));

        static void AssertQuotePrefixedText(IXLWorksheet sheet, string expectedText)
        {
            var matching = sheet.CellsUsed().Where(c => c.GetString() == expectedText).ToList();
            matching
                .Should()
                .NotBeEmpty($"expected neutralized text '{expectedText}' in sheet '{sheet.Name}'");
            foreach (var cell in matching)
            {
                cell.HasFormula.Should().BeFalse();
                cell.Style.IncludeQuotePrefix.Should().BeTrue();
            }
        }

        var coverSheet = wb.Worksheet("Cover");
        AssertQuotePrefixedText(coverSheet, "=CMD|'/C calc'!A0");
        AssertQuotePrefixedText(coverSheet, "=1+1");
        AssertQuotePrefixedText(coverSheet, "@SUM(1,1)");
        AssertQuotePrefixedText(coverSheet, "+2+2");

        var analyticsSheet = wb.Worksheet("Analytics");
        AssertQuotePrefixedText(analyticsSheet, "=HYPERLINK(\"https://evil.example\")");
        AssertQuotePrefixedText(analyticsSheet, "-1+1");
        var analyticsTexts = analyticsSheet.CellsUsed().Select(c => c.GetString()).ToList();
        analyticsTexts.Should().Contain("Revenue ('=1+1)");

        var dataSheet = wb.Worksheet("Subscriptions");
        dataSheet.Cell(1, 8).GetString().Should().Be("Amount ('=1+1)");
        dataSheet.Cell(1, 8).HasFormula.Should().BeFalse();

        foreach (var col in new[] { 2, 3, 11 })
        {
            var cell = dataSheet.Cell(2, col);
            cell.HasFormula.Should().BeFalse();
            cell.Style.IncludeQuotePrefix.Should().BeTrue();
        }
        dataSheet.Cell(2, 2).GetString().Should().Be("=Tenant()");
        dataSheet.Cell(2, 3).GetString().Should().Be("+Edition");
        dataSheet.Cell(2, 11).GetString().Should().Be("=PROMO()");
    }
}
