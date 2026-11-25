using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Receipts.GenerateSubscriptionReceipt;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Verifies field-level security (FLS) redaction across multi-format subscription exports
/// (CSV, Excel, PDF) and single-tenant subscription receipt PDFs.
/// </summary>
public sealed class SubscriptionExportAndReceiptFlsTests
{
    private static readonly Guid TenantId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private static IRestrictedFieldsResolver ResolverWith(params string[] fields)
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync("subscriptions", Arg.Any<CancellationToken>())
            .Returns(set);
        return resolver;
    }

    private static ICurrentUser PlatformCaller(bool systemProtectedAdmin = false)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Username.Returns("billing.operator");
        user.IsSystemProtectedAdmin.Returns(systemProtectedAdmin);
        user.HasPermission(Arg.Any<string>()).Returns(true);
        return user;
    }

    [Fact]
    public async Task ExportSubscriptions_RedactsRestrictedCellsAndDerivedTotals()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetAllSubscriptionsAsync(Arg.Any<CancellationToken>())
            .Returns([
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantId,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Monthly,
                    Currency = Currency.USD,
                    TotalAmount = 500m,
                    TotalAmountUsd = 500m,
                    ExchangeRateToUsd = 1m,
                    BaseAmount = 500m,
                    AppliedPromotionName = "VIP50",
                    PromotionDiscount = 50m,
                    StartDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    EndDate = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc),
                    CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    RefundType = RefundType.ProRata,
                    RefundAmount = 120m,
                },
            ]);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        tenantResolver
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [TenantId] = new(TenantId, "Confidential Club", "conf-club"),
                }
            );

        SubscriptionExportData? captured = null;
        var exportService = Substitute.For<ISubscriptionExportService>();
        exportService
            .GenerateCsvAsync(
                Arg.Do<SubscriptionExportData>(d => captured = d),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                new SubscriptionExportService().GenerateCsvAsync(ci.Arg<SubscriptionExportData>())
            );

        var handler = new ExportSubscriptionsQueryHandler(
            repo,
            tenantResolver,
            exportService,
            PlatformCaller(),
            Substitute.For<ICurrencyExchangeService>(),
            ResolverWith("tenantName", "refundAmount", "promotionName", "endDate")
        );

        var result = await handler.Handle(
            new ExportSubscriptionsQuery("csv"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Rows.Single().TenantName.Should().Be("[REDACTED]");
        captured.Rows.Single().PromotionName.Should().BeNull();
        captured.Rows.Single().EndDate.Should().BeNull();
        captured.Rows.Single().DaysUntilExpiry.Should().BeNull();
        captured.Rows.Single().RefundAmount.Should().BeNull();
        captured.TotalRefunded.Should().Be(0m);
        captured.NetRevenue.Should().Be(0m);

        var csv = Encoding.UTF8.GetString(result.Value.Data);
        csv.Should().NotContain("Confidential Club");
        csv.Should().NotContain("VIP50");
        csv.Should().NotContain("120.00");
    }

    [Fact]
    public async Task GenerateSubscriptionReceipt_RedactsRestrictedFieldsAndFilenameSlug()
    {
        var subRepo = Substitute.For<ISubscriptionRepository>();
        subRepo
            .GetAllForTenantAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantId,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Yearly,
                    Currency = Currency.USD,
                    BaseAmount = 1_200m,
                    TotalAmount = 1_000m,
                    TotalAmountUsd = 1_000m,
                    ExchangeRateToUsd = 1m,
                    AppliedPromotionName = "SECRET-DEAL",
                    PromotionDiscount = 200m,
                    StartDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                },
            ]);
        var overrideRepo = Substitute.For<IFeatureOverrideRepository>();
        overrideRepo.GetByTenantAsync(TenantId, Arg.Any<CancellationToken>()).Returns([]);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());
        tenantResolver
            .GetByIdAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(TenantId, "Private Club FC", "priv-club-fc"));

        SubscriptionReceiptData? captured = null;
        var exportService = Substitute.For<ISubscriptionExportService>();
        exportService
            .GenerateReceiptPdfAsync(
                Arg.Do<SubscriptionReceiptData>(d => captured = d),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult("%PDF-receipt"u8.ToArray()));

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-tenant").Returns(TenantId);

        var handler = new GenerateSubscriptionReceiptQueryHandler(
            subRepo,
            overrideRepo,
            tenantResolver,
            exportService,
            Substitute.For<ICurrencyExchangeService>(),
            idEnc,
            PlatformCaller(),
            permissionChecker: null,
            restrictedFieldsResolver: ResolverWith(
                "tenantName",
                "tenantCode",
                "promotionName",
                "baseAmount"
            )
        );

        var result = await handler.Handle(
            new GenerateSubscriptionReceiptQuery("enc-tenant"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantName.Should().Be("[REDACTED]");
        captured.TenantCode.Should().Be("[REDACTED]");
        captured.PromotionName.Should().BeNull();
        captured.BaseAmount.Should().Be(0m);
        result.Value.FileName.Should().NotContain("priv-club-fc");
        result.Value.FileName.Should().Contain("subscription-receipt-redacted-");
    }

    [Fact]
    public async Task ExportSubscriptions_SystemProtectedAdmin_ReceivesUnredactedData()
    {
        var repo = Substitute.For<ISubscriptionRepository>();
        repo.GetAllSubscriptionsAsync(Arg.Any<CancellationToken>())
            .Returns([
                new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantId,
                    Status = SubscriptionStatus.Active,
                    Type = SubscriptionType.Monthly,
                    Currency = Currency.USD,
                    TotalAmount = 500m,
                    TotalAmountUsd = 500m,
                    ExchangeRateToUsd = 1m,
                    BaseAmount = 500m,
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
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [TenantId] = new(TenantId, "Unredacted Club", "unredacted"),
                }
            );

        SubscriptionExportData? captured = null;
        var exportService = Substitute.For<ISubscriptionExportService>();
        exportService
            .GenerateCsvAsync(
                Arg.Do<SubscriptionExportData>(d => captured = d),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(Array.Empty<byte>()));

        var resolver = ResolverWith("tenantName", "totalAmount");
        var handler = new ExportSubscriptionsQueryHandler(
            repo,
            tenantResolver,
            exportService,
            PlatformCaller(systemProtectedAdmin: true),
            Substitute.For<ICurrencyExchangeService>(),
            resolver
        );

        var result = await handler.Handle(
            new ExportSubscriptionsQuery("csv"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured!.Rows.Single().TenantName.Should().Be("Unredacted Club");
        captured.Rows.Single().TotalAmount.Should().Be(500m);
        await resolver
            .DidNotReceive()
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
