using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Domain.Enums;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Services;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries.Receipts.GenerateSubscriptionReceipt;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Verifies field-level security (FLS) redaction across multi-format subscription exports
/// (CSV, Excel, PDF) and single-tenant subscription receipt PDFs via <see cref="IDocumentGenerationService"/>.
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

    private static IDocumentGenerationService CreateRenderBackedDocService(
        Action<ReportDocumentRequest>? onReport = null,
        Action<TransactionalDocumentRequest>? onTx = null
    )
    {
        var renderEngine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new SpreadsheetStreamEngine()
        );
        var docService = Substitute.For<IDocumentGenerationService>();

        docService
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async ci =>
            {
                var req = ci.Arg<ReportDocumentRequest>();
                onReport?.Invoke(req);
                var rendered = await renderEngine.RenderReportAsync(
                    req.Model,
                    DocumentBrandContext.CreateScripeDefault(req.Locale),
                    req.Format,
                    ci.Arg<CancellationToken>()
                );
                if (!string.IsNullOrWhiteSpace(req.FileNameOverride))
                {
                    rendered = rendered with { FileName = Path.GetFileName(req.FileNameOverride) };
                }

                return Result.Success(rendered);
            });

        docService
            .GenerateTransactionalDocumentAsync(
                Arg.Any<TransactionalDocumentRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async ci =>
            {
                var req = ci.Arg<TransactionalDocumentRequest>();
                onTx?.Invoke(req);
                var rendered = await renderEngine.RenderTransactionalDocumentAsync(
                    req.Model,
                    DocumentBrandContext.CreateScripeDefault(req.Locale),
                    req.Format,
                    ci.Arg<CancellationToken>()
                );
                if (!string.IsNullOrWhiteSpace(req.FileNameOverride))
                {
                    rendered = rendered with { FileName = Path.GetFileName(req.FileNameOverride) };
                }

                return Result.Success(rendered);
            });

        return docService;
    }

    [Fact]
    public async Task ExportSubscriptions_RedactsRestrictedCellsAndDerivedTotals()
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

        ReportDocumentRequest? captured = null;
        var docService = CreateRenderBackedDocService(onReport: req => captured = req);

        var handler = new ExportSubscriptionsQueryHandler(
            repo,
            tenantResolver,
            docService,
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
        var row = captured!.Model.Sections![0].Rows.Single();
        row["tenantName"].Should().Be("[REDACTED]");
        row["promotionName"].Should().BeNull();
        row["endDate"].Should().BeNull();
        row["daysUntilExpiry"].Should().BeNull();
        row["refundAmount"].Should().BeNull();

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

        TransactionalDocumentRequest? captured = null;
        var docService = CreateRenderBackedDocService(onTx: req => captured = req);

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-tenant").Returns(TenantId);

        var handler = new GenerateSubscriptionReceiptQueryHandler(
            subRepo,
            overrideRepo,
            tenantResolver,
            docService,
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
        captured!.Model.Recipient.Name.Should().Be("[REDACTED]");
        captured.Model.Recipient.ReferenceCode.Should().BeNull();
        captured.Model.MetadataFields!.Should().NotContain(m => m.Key == "Promotion");
        captured.Model.LineItems[0].LineTotal.Should().Be(0m);
        Encoding.ASCII.GetString(result.Value.Data.Take(5).ToArray()).Should().Be("%PDF-");
        result.Value.FileName.Should().NotContain("priv-club-fc");
        result.Value.FileName.Should().Contain("subscription-receipt-redacted-");
    }

    [Fact]
    public async Task ExportSubscriptions_SystemProtectedAdmin_ReceivesUnredactedData()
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

        ReportDocumentRequest? captured = null;
        var docService = CreateRenderBackedDocService(onReport: req => captured = req);

        var resolver = ResolverWith("tenantName", "totalAmount");
        var handler = new ExportSubscriptionsQueryHandler(
            repo,
            tenantResolver,
            docService,
            PlatformCaller(systemProtectedAdmin: true),
            Substitute.For<ICurrencyExchangeService>(),
            resolver
        );

        var result = await handler.Handle(
            new ExportSubscriptionsQuery("csv"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var row = captured!.Model.Sections![0].Rows.Single();
        row["tenantName"].Should().Be("Unredacted Club");
        row["totalAmount"].Should().Be("500.00");
        await resolver
            .DidNotReceive()
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
