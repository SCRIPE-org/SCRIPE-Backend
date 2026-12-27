using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Documents;
using Core.Infrastructure;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using QuestPDF.Infrastructure;
using SkiaSharp;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Core.Application.Tests.Documents;

public sealed class DocumentRenderingAndBrandingTests
{
    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void QuestPdfLicenseInitializer_ReadsConfigurationAndDefaultsToCommunity()
    {
        try
        {
            var defaultConfig = new ConfigurationBuilder().Build();
            QuestPdfLicenseInitializer
                .ResolveLicenseType(defaultConfig)
                .Should()
                .Be(LicenseType.Community);

            var proConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?> { ["QuestPDF:LicenseType"] = "Professional" }
                )
                .Build();
            QuestPdfLicenseInitializer.Configure(proConfig).Should().Be(LicenseType.Professional);
            QuestPDF.Settings.License.Should().Be(LicenseType.Professional);

            var entConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?> { ["QuestPDF:LicenseType"] = "enterprise" }
                )
                .Build();
            QuestPdfLicenseInitializer.Configure(entConfig).Should().Be(LicenseType.Enterprise);
            QuestPDF.Settings.License.Should().Be(LicenseType.Enterprise);

            var invalidConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?> { ["QuestPDF:LicenseType"] = "InvalidTier" }
                )
                .Build();
            var act = () => QuestPdfLicenseInitializer.ResolveLicenseType(invalidConfig);
            act.Should().Throw<InvalidOperationException>();
        }
        finally
        {
            QuestPdfLicenseInitializer.Configure(new ConfigurationBuilder().Build());
        }
    }

    [Theory]
    [InlineData(ReportChartKind.HorizontalBar, false)]
    [InlineData(ReportChartKind.HorizontalBar, true)]
    [InlineData(ReportChartKind.Bar, false)]
    [InlineData(ReportChartKind.Line, false)]
    [InlineData(ReportChartKind.Donut, true)]
    public void SkiaChartRenderer_RendersAllChartKindsInEnAndArabicRtlWithoutLeaks(
        ReportChartKind kind,
        bool isRtl
    )
    {
        DocumentFontRegistry.EnsureInitialized();

        var chart = new ReportChartModel(
            Title: isRtl ? "توزيع الإيرادات الشهرية" : "Monthly Revenue Distribution",
            Kind: kind,
            Points:
            [
                new ReportChartPoint(isRtl ? "القاهرة" : "Cairo", 420, 310),
                new ReportChartPoint(isRtl ? "الرياض" : "Riyadh", 680, 520),
                new ReportChartPoint(isRtl ? "دبي" : "Dubai", 510, 405),
            ],
            Subtitle: isRtl ? "مقارنة الربع الحالي" : "Quarter-over-quarter",
            PrimarySeriesLabel: isRtl ? "الحالي" : "Current",
            SecondarySeriesLabel: isRtl ? "السابق" : "Previous"
        );

        for (var i = 0; i < 20; i++)
        {
            var png = SkiaChartRenderer.RenderChart(chart, isRtl, width: 560, height: 260);
            png.Length.Should().BeGreaterThan(1000);
            png.Take(8).Should().Equal(PngMagic);
        }

        SkiaChartRenderer.RenderChart(chart, isRtl, width: 0, height: 260).Should().BeEmpty();
        SkiaChartRenderer.RenderChart(chart with { Points = [] }, isRtl).Should().BeEmpty();
    }

    [Fact]
    public void DocumentBranding_AllThreeModes_EnforceWhiteLabelNonLeakAndWcagContrast()
    {
        var validLogo = CreateSolidPngLogo(48, 24);

        var scripeDefault = DocumentBrandContext.CreateScripeDefault("en", "Al Ahly SC");
        var resolvedDefault = ResolvedDocumentPalette.Resolve(scripeDefault);
        resolvedDefault.ShowScripeMark.Should().BeTrue();
        resolvedDefault.PrimaryHex.Should().Be(NexusDocumentPalette.VoidHex);
        resolvedDefault.AccentHex.Should().Be(NexusDocumentPalette.SignalLimeHex);
        resolvedDefault.AccentInkHex.Should().Be(NexusDocumentPalette.VoidHex);
        DocumentColorHelper
            .GetContrastRatio(
                resolvedDefault.LightAccentTextHex,
                NexusDocumentPalette.LightGroundHex
            )
            .Should()
            .BeGreaterThanOrEqualTo(4.5);

        var coBranded = new DocumentBrandContext(
            Mode: DocumentBrandingMode.CoBranded,
            TenantName: "Al Ahly SC",
            CompanyDisplayName: "Al Ahly Sporting Club",
            LogoBytes: validLogo,
            LogoMimeType: "image/png",
            PrimaryHex: "#B4232A",
            AccentHex: "#C6FF00",
            LightAccentTextHex: "#C6FF00", // low-contrast lime input must be auto-corrected on light surfaces
            Locale: "ar",
            IsRtl: true,
            FooterText: "Powered by SCRIPE",
            ShowScripeFooterMark: true
        );
        var resolvedCo = ResolvedDocumentPalette.Resolve(coBranded);
        resolvedCo.ShowScripeMark.Should().BeTrue();
        resolvedCo.ValidatedLogoBytes.Should().NotBeNull();
        DocumentColorHelper
            .GetContrastRatio(resolvedCo.LightAccentTextHex, NexusDocumentPalette.LightGroundHex)
            .Should()
            .BeGreaterThanOrEqualTo(4.5);

        var whiteLabelNoLogo = new DocumentBrandContext(
            Mode: DocumentBrandingMode.TenantWhiteLabel,
            TenantName: "Wadi Degla SC",
            CompanyDisplayName: "Wadi Degla Clubs",
            LogoBytes: null,
            LogoMimeType: null,
            PrimaryHex: "#0B0D10",
            AccentHex: "#F5C400",
            LightAccentTextHex: "#765700",
            Locale: "en",
            IsRtl: false,
            FooterText: "Generated by SCRIPE", // must be stripped in white-label mode!
            ShowScripeFooterMark: true // must be overridden to false!
        );
        var resolvedWl = ResolvedDocumentPalette.Resolve(whiteLabelNoLogo);
        resolvedWl.ShowScripeMark.Should().BeFalse();
        resolvedWl.FooterText.Should().BeNull();
        resolvedWl.Monogram.Should().Be("WD");
        resolvedWl.DisplayName.Should().Be("Wadi Degla Clubs");
        resolvedWl.ValidatedLogoBytes.Should().BeNull();

        var corruptLogoFallback = whiteLabelNoLogo with
        {
            LogoBytes = Encoding.UTF8.GetBytes("not-an-image"),
        };
        ResolvedDocumentPalette.Resolve(corruptLogoFallback).ValidatedLogoBytes.Should().BeNull();
    }

    [Theory]
    [InlineData(
        DocumentArtifactClass.ExecutiveReport,
        DocumentBrandingMode.ScripeDefault,
        "en",
        false
    )]
    [InlineData(DocumentArtifactClass.ExecutiveReport, DocumentBrandingMode.CoBranded, "ar", true)]
    [InlineData(
        DocumentArtifactClass.OperationalReport,
        DocumentBrandingMode.TenantWhiteLabel,
        "en",
        false
    )]
    [InlineData(
        DocumentArtifactClass.OperationalReport,
        DocumentBrandingMode.TenantWhiteLabel,
        "ar",
        true
    )]
    public async Task RenderReportAsync_Pdf_GeneratesValidPdfAcrossModesAndLocales(
        DocumentArtifactClass artifactClass,
        DocumentBrandingMode brandingMode,
        string locale,
        bool isRtl
    )
    {
        var engine = CreateRenderEngine();
        var brand = new DocumentBrandContext(
            Mode: brandingMode,
            TenantName: isRtl ? "نادي وادي دجلة" : "Wadi Degla SC",
            CompanyDisplayName: isRtl ? "نادي وادي دجلة الرياضي" : "Wadi Degla Sporting Club",
            LogoBytes: brandingMode == DocumentBrandingMode.CoBranded
                ? CreateSolidPngLogo(64, 32)
                : null,
            LogoMimeType: "image/png",
            PrimaryHex: "#0B0D10",
            AccentHex: "#C6FF00",
            LightAccentTextHex: "#4C6200",
            Locale: locale,
            IsRtl: isRtl,
            FooterText: brandingMode == DocumentBrandingMode.TenantWhiteLabel
                ? "Wadi Degla Confidential"
                : null,
            ShowScripeFooterMark: brandingMode != DocumentBrandingMode.TenantWhiteLabel
        );

        var model = CreateSampleReportModel(artifactClass, isRtl);
        var file = await engine.RenderReportAsync(model, brand, CoreDocumentFormat.Pdf);

        file.ContentType.Should().Be("application/pdf");
        file.FileName.Should().EndWith(".pdf");
        file.Content.Length.Should().BeGreaterThan(2000);
        Encoding.ASCII.GetString(file.Content, 0, 7).Should().Be("%PDF-1.");
    }

    [Theory]
    [InlineData(TransactionalDocumentKind.Invoice, false)]
    [InlineData(TransactionalDocumentKind.Invoice, true)]
    [InlineData(TransactionalDocumentKind.PaymentReceipt, false)]
    [InlineData(TransactionalDocumentKind.Payslip, true)]
    [InlineData(TransactionalDocumentKind.Statement, false)]
    [InlineData(TransactionalDocumentKind.Certificate, false)]
    public async Task RenderTransactionalDocumentAsync_AllKinds_GeneratesValidPdfWithQr(
        TransactionalDocumentKind kind,
        bool isRtl
    )
    {
        var engine = CreateRenderEngine();
        var brand = new DocumentBrandContext(
            Mode: DocumentBrandingMode.TenantWhiteLabel,
            TenantName: "Nile Athletics",
            CompanyDisplayName: isRtl ? "نادي النيل الرياضي" : "Nile Athletics Club",
            LogoBytes: null,
            LogoMimeType: null,
            PrimaryHex: "#15181C",
            AccentHex: "#C6FF00",
            LightAccentTextHex: "#4C6200",
            Locale: isRtl ? "ar" : "en",
            IsRtl: isRtl,
            FooterText: "Confidential",
            ShowScripeFooterMark: false
        );

        var model = new TransactionalDocumentModel(
            Kind: kind,
            DocumentNumber: $"{kind.ToString().ToUpperInvariant()}-2026-0042",
            Title: isRtl ? $"مستند {kind}" : $"{kind} Document",
            CurrencyCode: "EGP",
            IssuedAtUtc: new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc),
            Issuer: new TransactionalContactBlock(
                Name: isRtl ? "نادي النيل الرياضي" : "Nile Athletics Club",
                TaxRegistrationNumber: "EG-123-456-789",
                City: isRtl ? "القاهرة" : "Cairo",
                Country: "EG",
                Email: "billing@nileathletics.example"
            ),
            Recipient: new TransactionalContactBlock(
                Name: isRtl ? "سيف مصطفى" : "Seif Moustafa",
                AddressLine1: "14 Nile Corniche",
                City: isRtl ? "الجيزة" : "Giza",
                Country: "EG",
                Email: "member@nileathletics.example"
            ),
            LineItems:
            [
                new TransactionalLineItem(
                    Description: isRtl ? "اشتراك أكاديمية كرة القدم" : "Football Academy Term Fee",
                    Quantity: 1,
                    UnitPrice: 2500m,
                    LineTotal: 2500m
                ),
                new TransactionalLineItem(
                    Description: isRtl ? "رسوم إدارية" : "User Deduction",
                    Quantity: 1,
                    UnitPrice: 150m,
                    LineTotal: 150m,
                    IsDeduction: kind == TransactionalDocumentKind.Payslip
                ),
            ],
            Subtotal: 2650m,
            Total: 3021m,
            DueAtUtc: new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc),
            PaidAtUtc: new DateTime(2026, 12, 11, 12, 5, 0, DateTimeKind.Utc),
            StatusLabel: isRtl ? "مدفوع" : "PAID",
            IsPaidStatus: true,
            PaymentMethod: "Card •••• 4242",
            PaymentReference: "pi_3QxVerify001",
            TaxTotal: 371m,
            TaxLabel: "VAT (14%)",
            MetadataFields:
            [
                new("Branch", isRtl ? "فرع الجزيرة" : "Gezira Branch"),
                new("Cycle", "2026-Q4"),
            ],
            VerificationCode: "VER-2026-0042",
            VerificationQrPayload: "https://verify.example/docs/VER-2026-0042",
            Notes: [isRtl ? "شكراً لتعاملكم معنا" : "Thank you for your membership."],
            Footnotes: ["Immutable financial record snapshot."]
        );

        var file = await engine.RenderTransactionalDocumentAsync(
            model,
            brand,
            CoreDocumentFormat.Pdf
        );
        file.ContentType.Should().Be("application/pdf");
        file.Content.Length.Should().BeGreaterThan(2000);
        Encoding.ASCII.GetString(file.Content, 0, 7).Should().Be("%PDF-1.");
    }

    [Theory]
    [InlineData(CoreDocumentFormat.Csv)]
    [InlineData(CoreDocumentFormat.Tsv)]
    public async Task RenderReportAsync_EmptyReportPreservesAvailableHeaders(
        CoreDocumentFormat format
    )
    {
        var engine = CreateRenderEngine();
        var model = CreateSampleReportModel(DocumentArtifactClass.OperationalReport, isRtl: false);
        var brand = DocumentBrandContext.CreateScripeDefault("en");
        var empty = await engine.RenderReportAsync(model with { Sections = [] }, brand, format);
        Encoding.UTF8.GetString(empty.Content).Should().Be("\uFEFF\r\n");

        var section = model.Sections!.First();
        var headerOnly = section with { Columns = [section.Columns[0]], Rows = [] };
        var file = await engine.RenderReportAsync(
            model with
            {
                Sections = [headerOnly],
            },
            brand,
            format
        );
        Encoding.UTF8.GetString(file.Content).Should().Be("\uFEFF\"Member\"\r\n");
    }

    [Fact]
    public async Task RenderReportAsync_CsvAndTsv_WritesUtf8BomQuotedAndFormulaNeutralized()
    {
        var engine = CreateRenderEngine();
        var model = CreateSampleReportModel(DocumentArtifactClass.OperationalReport, isRtl: false);
        var brand = DocumentBrandContext.CreateScripeDefault("en");

        var csvFile = await engine.RenderReportAsync(model, brand, CoreDocumentFormat.Csv);
        csvFile.ContentType.Should().StartWith("text/csv");
        csvFile.Content.Take(3).Should().Equal(Encoding.UTF8.GetPreamble());

        var csvText = Encoding.UTF8.GetString(csvFile.Content[3..]);
        csvText.Should().Contain("\"'=1+1\"");
        csvText.Should().Contain("\"'=CMD()\"");
        csvText.Should().Contain("\"'+201001234567\"");

        var tsvFile = await engine.RenderReportAsync(model, brand, CoreDocumentFormat.Tsv);
        tsvFile.ContentType.Should().StartWith("text/tab-separated-values");
        Encoding.UTF8.GetString(tsvFile.Content[3..]).Should().Contain("\t");
    }

    [Fact]
    public async Task ArtifactStorageService_DeleteExpiredPrefixAsync_DeletesOnlyExpiredMatchingItems()
    {
        var blobStorage = Substitute.For<IBlobStorage>();
        var clock = Substitute.For<IDateTimeProvider>();
        var now = new DateTime(2026, 12, 11, 18, 0, 0, DateTimeKind.Utc);
        clock.UtcNow.Returns(now);

        blobStorage
            .ListAsync("artifacts", "reports/", Arg.Any<CancellationToken>())
            .Returns([
                new BlobObjectSummary(
                    "reports/old.pdf",
                    new DateTimeOffset(now.AddHours(-80), TimeSpan.Zero)
                ),
                new BlobObjectSummary(
                    "reports/fresh.pdf",
                    new DateTimeOffset(now.AddHours(-12), TimeSpan.Zero)
                ),
            ]);
        blobStorage
            .DeleteAsync("artifacts", "reports/old.pdf", Arg.Any<CancellationToken>())
            .Returns(true);

        var sut = new ArtifactStorageService(blobStorage, clock);
        var deleted = await sut.DeleteExpiredPrefixAsync(
            "artifacts",
            "reports/",
            ArtifactStorageCategory.Report
        );

        deleted.Should().Be(1);
        await blobStorage
            .Received(1)
            .DeleteAsync("artifacts", "reports/old.pdf", Arg.Any<CancellationToken>());
        await blobStorage
            .DidNotReceive()
            .DeleteAsync("artifacts", "reports/fresh.pdf", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CoreInfrastructure_DiRegistersDocumentRenderEngineAndArtifactStorageService()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:Secret"] = "test-signing-secret-that-is-at-least-32-characters-long",
                    ["Database:Provider"] = "SqlServer",
                    ["ConnectionStrings:DefaultConnection"] =
                        "Server=(localdb)\\mssqllocaldb;Database=ScripeTest;Trusted_Connection=True;",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<IBlobStorage>());
        services.AddCoreInfrastructure(config);

        using var provider = services.BuildServiceProvider();
        provider
            .GetRequiredService<IDocumentRenderEngine>()
            .Should()
            .BeOfType<DocumentRenderEngine>();
        provider
            .GetRequiredService<IArtifactStorageService>()
            .Should()
            .BeOfType<ArtifactStorageService>();
    }

    private static DocumentRenderEngine CreateRenderEngine() =>
        new(
            new QuestPdfDocumentRenderer(),
            new Infrastructure.DataExchange.SpreadsheetStreamEngine()
        );

    private static byte[] CreateSolidPngLogo(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(0xC6, 0xFF, 0x00));
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static ReportDocumentModel CreateSampleReportModel(
        DocumentArtifactClass artifactClass,
        bool isRtl
    ) =>
        new(
            ReportKey: "finance.revenue-summary",
            ArtifactClass: artifactClass,
            Title: isRtl ? "تقرير ملخص الإيرادات" : "Revenue Executive Summary",
            GeneratedAtUtc: new DateTime(2026, 12, 11, 15, 0, 0, DateTimeKind.Utc),
            Subtitle: isRtl ? "تحليل الاشتراكات والحجوزات" : "Subscriptions and bookings breakdown",
            CategoryBadge: artifactClass == DocumentArtifactClass.ExecutiveReport
                ? "EXECUTIVE"
                : "OPERATIONAL",
            ScopeBadgeLabel: isRtl ? "النطاق: الفرع الرئيسي" : "Scope: Main Branch",
            GeneratedByDisplay: "finance-director@club.example",
            PeriodFromUtc: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            PeriodToUtc: new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc),
            AppliedFilters: [new("Status", "Paid"), new("Currency", "EGP")],
            KpiCards:
            [
                new ReportKpiCard(
                    isRtl ? "إجمالي الإيرادات" : "Gross Revenue",
                    "485,200 EGP",
                    "+14.2%"
                ),
                new ReportKpiCard(isRtl ? "الفواتير المدفوعة" : "Paid Invoices", "1,240", "+8.1%"),
                new ReportKpiCard(
                    isRtl ? "المتأخرات" : "Overdue",
                    "12,400 EGP",
                    "-3.4%",
                    IsPositiveTrend: false,
                    IsAlert: true
                ),
            ],
            Charts:
            [
                new ReportChartModel(
                    Title: isRtl ? "الإيرادات حسب الفرع" : "Revenue by Branch",
                    Kind: ReportChartKind.HorizontalBar,
                    Points:
                    [
                        new ReportChartPoint(isRtl ? "فرع القاهرة" : "Cairo Branch", 280_000),
                        new ReportChartPoint(isRtl ? "فرع الإسكندرية" : "Alex Branch", 205_200),
                    ]
                ),
            ],
            Sections:
            [
                new ReportTableSection(
                    Title: isRtl ? "سجل المعاملات" : "Transactions Ledger",
                    Columns:
                    [
                        new ReportColumnSpec(
                            "MemberName",
                            "Member",
                            "العضو",
                            ReportColumnKind.Text,
                            RelativeWidth: 2f
                        ),
                        new ReportColumnSpec(
                            "Phone",
                            "Phone",
                            "الهاتف",
                            ReportColumnKind.Phone,
                            RelativeWidth: 1.5f
                        ),
                        new ReportColumnSpec(
                            "Amount",
                            "Amount",
                            "المبلغ",
                            ReportColumnKind.Currency,
                            RelativeWidth: 1.2f,
                            AlignRight: true
                        ),
                        new ReportColumnSpec(
                            "Notes",
                            "Notes",
                            "ملاحظات",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.5f
                        ),
                    ],
                    Rows:
                    [
                        new Dictionary<string, string?>
                        {
                            ["MemberName"] = isRtl ? "أحمد طارق" : "Ahmed Tarek",
                            ["Phone"] = "+201001234567",
                            ["Amount"] = "1500.00",
                            ["Notes"] = "=1+1",
                        },
                        new Dictionary<string, string?>
                        {
                            ["MemberName"] = "Sara Nabil",
                            ["Phone"] = "+966501234567",
                            ["Amount"] = "2200.50",
                            ["Notes"] = "=CMD()",
                        },
                    ]
                ),
            ],
            Footnotes: ["Verified against tenant RLS scope."]
        );
}
