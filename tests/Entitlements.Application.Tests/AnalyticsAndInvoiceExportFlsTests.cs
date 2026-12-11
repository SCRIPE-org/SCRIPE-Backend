using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Domain.Enums;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Services;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.ExportAnalytics;
using Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;
using Entitlements.Application.Queries.Billing.GetInvoicePdf;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Services;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Verifies field-level security (FLS) redaction across revenue analytics CSV/Excel/PDF
/// exports, on-demand analytics report PDFs, and QuestPDF invoice downloads.
/// </summary>
public sealed class AnalyticsAndInvoiceExportFlsTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid InvoiceId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private static IRestrictedFieldsResolver ResolverWith(string resource, params string[] fields)
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        var set = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
        resolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                string.Equals(ci.Arg<string>(), resource, StringComparison.OrdinalIgnoreCase)
                    ? set
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            );
        return resolver;
    }

    private static ICurrentUser PlatformCaller(bool systemProtectedAdmin = false)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Username.Returns("finance.analyst");
        user.IsSystemProtectedAdmin.Returns(systemProtectedAdmin);
        user.IsSuperAdmin.Returns(false);
        user.HasPermission(Arg.Any<string>()).Returns(true);
        return user;
    }

    private static AnalyticsSnapshot SampleSnapshot() =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Month = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            MrrStart = 10_000m,
            MrrEnd = 12_500m,
            MrrNew = 3_000m,
            MrrExpansion = 500m,
            MrrContraction = 400m,
            MrrChurn = 600m,
            MrrReactivation = 0m,
            ActiveSubscriptions = 42,
            TrialSubscriptions = 10,
            TrialConversions = 4,
            ChurnedSubscriptions = 2,
            Arpu = 297.62m,
            Currency = "USD",
        };

    [Fact]
    public async Task ExportAnalytics_RedactsRestrictedKpisMrrAndHealthFieldsBeforeSerialization()
    {
        var snapshotRepo = Substitute.For<IAnalyticsSnapshotRepository>();
        snapshotRepo
            .GetPlatformAggregatesAsync(
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([SampleSnapshot()]);

        ReportDocumentRequest? captured = null;
        var renderEngine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new Core.Infrastructure.DataExchange.SpreadsheetStreamEngine()
        );
        var docService = Substitute.For<IDocumentGenerationService>();
        docService
            .GenerateReportDocumentAsync(
                Arg.Do<ReportDocumentRequest>(r => captured = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(async ci =>
            {
                var req = ci.Arg<ReportDocumentRequest>();
                var rendered = await renderEngine.RenderReportAsync(
                    req.Model,
                    DocumentBrandContext.CreateScripeDefault(req.Locale),
                    req.Format,
                    ci.Arg<CancellationToken>()
                );
                return Result.Success(rendered);
            });

        var permissions = Substitute.For<IPermissionChecker>();
        permissions.GetCurrentTenantId().Returns((Guid?)null);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(TenantId).Returns("enc-tenant-aaa");

        var resolver = ResolverWith(
            "revenue_analytics",
            "currentMrr",
            "generatedBy",
            "tenantName",
            "mrrChurn"
        );
        var handler = new ExportAnalyticsCommandHandler(
            snapshotRepo,
            docService,
            PlatformCaller(),
            idEnc,
            permissions,
            resolver
        );

        var result = await handler.Handle(
            new ExportAnalyticsCommand("csv", null, null, null, true, false, true, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Model.GeneratedByDisplay.Should().BeNull();
        captured.Model.KpiCards![0].Value.Should().Be("USD 0.00");
        captured.Model.Sections![0].Rows.Single()["mrrEnd"].Should().Be("0.00");
        captured.Model.Sections![0].Rows.Single()["churn"].Should().Be("0.00");
        captured.Model.Sections![1].Rows.Single()["tenantName"].Should().Be("[REDACTED]");
        captured.Model.Sections![1].Rows.Single()["currentMrr"].Should().Be("0.00");

        var csv = Encoding.UTF8.GetString(result.Value);
        csv.Should().NotContain("finance.analyst");
        csv.Should().NotContain("12,500.00");
        csv.Should().NotContain("150,000.00");
    }

    [Fact]
    public async Task GenerateAnalyticsReport_RedactsRestrictedFieldsBeforePdfGeneration()
    {
        var snapshotRepo = Substitute.For<IAnalyticsSnapshotRepository>();
        snapshotRepo
            .GetPlatformAggregatesAsync(
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([SampleSnapshot()]);

        ReportDocumentRequest? captured = null;
        var docService = Substitute.For<IDocumentGenerationService>();
        docService
            .GenerateReportDocumentAsync(
                Arg.Do<ReportDocumentRequest>(r => captured = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new GeneratedDocumentFile(
                        "%PDF-stub"u8.ToArray(),
                        "application/pdf",
                        "analytics.pdf"
                    )
                )
            );

        var permissions = Substitute.For<IPermissionChecker>();
        permissions.GetCurrentTenantId().Returns((Guid?)null);

        var resolver = ResolverWith("analytics", "arpu", "mrrMovements");
        var handler = new GenerateAnalyticsReportCommandHandler(
            snapshotRepo,
            docService,
            PlatformCaller(),
            permissions,
            resolver
        );

        var result = await handler.Handle(
            new GenerateAnalyticsReportCommand(null, null, null, "USD"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Model.KpiCards![1].Value.Should().Be("USD 0.00");
        captured.Model.KpiCards[1].DeltaText.Should().Be("Active Subs: 42");
        captured.Model.Sections!.Should().NotContain(s => s.Title == "MRR Movement");
    }

    [Fact]
    public async Task GetInvoicePdf_RedactsRestrictedFieldsAndProducesValidPdfBytes()
    {
        var invoice = new Invoice
        {
            Id = InvoiceId,
            TenantId = TenantId,
            InvoiceNumber = "INV-2026-99999",
            Currency = Currency.USD,
            SubTotal = 1_000m,
            DiscountAmount = 150m,
            TaxAmount = 85m,
            Total = 935m,
            Status = InvoiceStatus.Paid,
            CreatedAt = new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 4, 15, 0, 0, 0, DateTimeKind.Utc),
            PaidAt = new DateTime(2026, 4, 5, 0, 0, 0, DateTimeKind.Utc),
            BillingCycle = BillingCycle.Monthly,
            Notes = "Internal VIP side-letter discount",
            LineItems =
            [
                new InvoiceLineItem
                {
                    InvoiceId = InvoiceId,
                    TenantId = TenantId,
                    Description = "Enterprise Tier Seat Pack",
                    Quantity = 10,
                    UnitPrice = 100m,
                    Total = 1_000m,
                },
            ],
        };

        var restricted = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "invoiceNumber",
            "tenantName",
            "tenantDomain",
            "notes",
            "discountAmount",
            "paidAt",
            "total",
            "lineItems.description",
        };
        var model = InvoicePdfRedactionHelper.BuildModel(
            invoice,
            "Acme Sports Club",
            "acme-club",
            restricted
        );

        model.InvoiceNumber.Should().Be("[REDACTED]");
        model.TenantName.Should().Be("[REDACTED]");
        model.TenantDomain.Should().BeEmpty();
        model.Notes.Should().BeNull();
        model.ShowDiscount.Should().BeFalse();
        model.PaidAtDisplay.Should().BeNull();
        model.PaidConfirmationText.Should().NotContain("Apr 05, 2026");
        model.TotalDisplay.Should().Be("[REDACTED]");
        model.LineItems.Single().Description.Should().Be("[REDACTED]");
        model.LineItems.Single().Total.Should().Be("[REDACTED]");
        model.SubTotalDisplay.Should().Be("1,000.00");

        var repo = Substitute.For<IInvoiceRepository>();
        repo.GetByIdAsync(InvoiceId, Arg.Any<CancellationToken>()).Returns(invoice);
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(TenantId, "Acme Sports Club", "acme-club"));
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-inv").Returns(InvoiceId);
        var permissions = Substitute.For<IPermissionChecker>();
        permissions.CanAccessTenantAsync(TenantId, Arg.Any<CancellationToken>()).Returns(true);

        var renderEngine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new Core.Infrastructure.DataExchange.SpreadsheetStreamEngine()
        );
        var docService = Substitute.For<IDocumentGenerationService>();
        TransactionalDocumentRequest? capturedDoc = null;
        docService
            .GenerateTransactionalDocumentAsync(
                Arg.Do<TransactionalDocumentRequest>(r => capturedDoc = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var req = ci.Arg<TransactionalDocumentRequest>();
                return renderEngine
                    .RenderTransactionalDocumentAsync(
                        req.Model,
                        DocumentBrandContext.CreateScripeDefault(req.Locale, "Acme Sports Club"),
                        req.Format,
                        ci.Arg<CancellationToken>()
                    )
                    .ContinueWith(t => Result.Success(t.Result), TaskScheduler.Default);
            });

        var handler = new GetInvoicePdfQueryHandler(
            repo,
            tenantResolver,
            idEnc,
            permissions,
            docService,
            ResolverWith("invoices", "notes", "total")
        );

        var pdfResult = await handler.Handle(
            new GetInvoicePdfQuery("enc-inv"),
            CancellationToken.None
        );
        pdfResult.IsSuccess.Should().BeTrue();
        capturedDoc.Should().NotBeNull();
        capturedDoc!.Model.DocumentNumber.Should().Be("INV-2026-99999");
        capturedDoc.Model.Recipient.Name.Should().Be("Acme Sports Club");
        capturedDoc
            .Model.Notes!.Should()
            .NotContain(n => n.Contains("VIP side-letter", StringComparison.OrdinalIgnoreCase));
        capturedDoc.Model.Total.Should().Be(0m);
        capturedDoc.Model.LineItems.Single().LineTotal.Should().Be(0m);
        Encoding.ASCII.GetString(pdfResult.Value.Take(5).ToArray()).Should().Be("%PDF-");

        // Full redaction through handler when invoiceNumber/tenantName/discountAmount/paidAt/total are restricted
        var fullyRedactedHandler = new GetInvoicePdfQueryHandler(
            repo,
            tenantResolver,
            idEnc,
            permissions,
            docService,
            ResolverWith(
                "invoices",
                "invoiceNumber",
                "tenantName",
                "notes",
                "discountAmount",
                "paidAt",
                "total"
            )
        );
        var fullyRedactedResult = await fullyRedactedHandler.Handle(
            new GetInvoicePdfQuery("enc-inv"),
            CancellationToken.None
        );
        fullyRedactedResult.IsSuccess.Should().BeTrue();
        capturedDoc!.Model.DocumentNumber.Should().Be("[REDACTED]");
        capturedDoc.Model.Recipient.Name.Should().Be("[REDACTED]");
        capturedDoc.Model.DiscountTotal.Should().Be(0m);
        capturedDoc.Model.Total.Should().Be(0m);
        capturedDoc.Model.PaidAtUtc.Should().BeNull();
    }
}
