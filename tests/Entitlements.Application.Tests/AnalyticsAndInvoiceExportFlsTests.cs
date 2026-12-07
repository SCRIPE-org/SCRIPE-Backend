using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Domain.Enums;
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

        AnalyticsExportData? captured = null;
        var exportService = Substitute.For<IAnalyticsExportService>();
        exportService
            .GenerateCsvAsync(
                Arg.Do<AnalyticsExportData>(d => captured = d),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                new AnalyticsExportService().GenerateCsvAsync(ci.Arg<AnalyticsExportData>())
            );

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
            exportService,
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
        captured!.CurrentMrr.Should().Be(0m);
        captured.CurrentArr.Should().Be(0m);
        captured.GeneratedBy.Should().BeEmpty();
        captured.MrrMovements.Single().MrrEnd.Should().Be(0m);
        captured.MrrMovements.Single().Churn.Should().Be(0m);
        captured.HealthScores.Single().TenantName.Should().Be("[REDACTED]");
        captured.HealthScores.Single().CurrentMrr.Should().Be(0m);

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

        AnalyticsExportData? captured = null;
        var exportService = Substitute.For<IAnalyticsExportService>();
        exportService
            .GeneratePdfAsync(
                Arg.Do<AnalyticsExportData>(d => captured = d),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult("%PDF-stub"u8.ToArray()));

        var permissions = Substitute.For<IPermissionChecker>();
        permissions.GetCurrentTenantId().Returns((Guid?)null);

        var resolver = ResolverWith("analytics", "arpu", "mrrMovements");
        var handler = new GenerateAnalyticsReportCommandHandler(
            snapshotRepo,
            exportService,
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
        captured!.Arpu.Should().Be(0m);
        captured.MrrMovements.Should().BeEmpty();
        captured.ActiveSubscriptions.Should().Be(42);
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

        var handler = new GetInvoicePdfQueryHandler(
            repo,
            tenantResolver,
            idEnc,
            permissions,
            ResolverWith("invoices", "notes", "total")
        );

        var pdfResult = await handler.Handle(
            new GetInvoicePdfQuery("enc-inv"),
            CancellationToken.None
        );
        pdfResult.IsSuccess.Should().BeTrue();
        Encoding.ASCII.GetString(pdfResult.Value.Take(5).ToArray()).Should().Be("%PDF-");
    }
}
