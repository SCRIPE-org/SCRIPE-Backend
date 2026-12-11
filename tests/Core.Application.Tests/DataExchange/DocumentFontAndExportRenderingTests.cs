using System.Text;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Services;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using SkiaSharp;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Core.Application.Tests.DataExchange;

public sealed class DocumentFontAndExportRenderingTests
{
    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void EnsureInitialized_LoadsEmbeddedInterAndCairoFontsSafelyAndIdempotently()
    {
        Parallel.For(0, 16, _ => DocumentFontRegistry.EnsureInitialized());

        DocumentFontRegistry.IsInitialized.Should().BeTrue();
        DocumentFontRegistry.RegisteredFontResources.Count.Should().Be(10);

        var assembly = typeof(DocumentFontRegistry).Assembly;
        foreach (var resourceName in DocumentFontRegistry.RegisteredFontResources)
        {
            using var stream = assembly.GetManifestResourceStream(resourceName);
            stream.Should().NotBeNull($"embedded font '{resourceName}' must exist");
            stream!.Length.Should().BeGreaterThan(10_000);
        }

        var interRegular = DocumentFontRegistry.GetSkiaTypeface(bold: false, preferArabic: false);
        var interBold = DocumentFontRegistry.GetSkiaTypeface(bold: true, preferArabic: false);
        var cairoRegular = DocumentFontRegistry.GetSkiaTypeface(bold: false, preferArabic: true);
        var cairoBold = DocumentFontRegistry.GetSkiaTypeface(bold: true, preferArabic: true);

        interRegular.FamilyName.Should().Contain("Inter");
        interBold.FamilyName.Should().Contain("Inter");
        cairoRegular.FamilyName.Should().Be("Cairo");
        cairoBold.FamilyName.Should().Be("Cairo");

        DocumentFontRegistry
            .GetSkiaTypefaceForText("نادي الأهلي الرياضي")
            .FamilyName.Should()
            .Be("Cairo");
        DocumentFontRegistry
            .GetSkiaTypefaceForText("Al Ahly Sporting Club")
            .FamilyName.Should()
            .Contain("Inter");
    }

    [Fact]
    public void SkiaChartRenderer_RendersValidPngWithoutNativeLeaksOrExceptions()
    {
        var donutChart = new ReportChartModel(
            Title: "Event Distribution",
            Kind: ReportChartKind.Donut,
            Points:
            [
                new ReportChartPoint("Login", 120),
                new ReportChartPoint("Export", 45),
                new ReportChartPoint("تصدير البيانات", 30),
            ]
        );
        var barChart = new ReportChartModel(
            Title: "نشاط المستخدمين - Activity",
            Kind: ReportChartKind.Bar,
            Points:
            [
                new ReportChartPoint("Admin", 50),
                new ReportChartPoint("مدير", 35),
                new ReportChartPoint("Coach", 20),
            ]
        );
        var lineChart = new ReportChartModel(
            Title: "Daily Trend",
            Kind: ReportChartKind.Line,
            Points:
            [
                new ReportChartPoint("12-01", 42, 3),
                new ReportChartPoint("12-02", 58, 1),
                new ReportChartPoint("12-03", 64, 2),
            ],
            PrimarySeriesLabel: "Success",
            SecondarySeriesLabel: "Failure"
        );

        for (var i = 0; i < 50; i++)
        {
            var piePng = SkiaChartRenderer.RenderChart(
                donutChart,
                isRtl: false,
                width: 500,
                height: 300
            );
            var barPng = SkiaChartRenderer.RenderChart(
                barChart,
                isRtl: true,
                width: 500,
                height: 250
            );
            var linePng = SkiaChartRenderer.RenderChart(
                lineChart,
                isRtl: false,
                width: 500,
                height: 250
            );

            piePng.Take(8).Should().Equal(PngMagic);
            barPng.Take(8).Should().Equal(PngMagic);
            linePng.Take(8).Should().Equal(PngMagic);
        }

        SkiaChartRenderer.RenderChart(donutChart, width: 0, height: 100).Should().BeEmpty();
        SkiaChartRenderer.RenderChart(barChart, width: 100, height: 0).Should().BeEmpty();
        SkiaChartRenderer.RenderChart(lineChart, width: -1, height: 100).Should().BeEmpty();
    }

    [Fact]
    public async Task ImageService_ProcessAndSaveAsync_CropsAndEncodesWebpCleanly()
    {
        byte[]? capturedWebp = null;
        var fileService = Substitute.For<IFileService>();
        fileService.GenerateUniqueFileName(Arg.Any<string>()).Returns(call => call.Arg<string>());
        fileService
            .SaveFileAsync(
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async call =>
            {
                var input = call.ArgAt<Stream>(0);
                using var ms = new MemoryStream();
                await input.CopyToAsync(ms);
                capturedWebp = ms.ToArray();
                return "/api/files/profile-images/avatar.webp";
            });

        var config = new ConfigurationBuilder().Build();
        var sut = new ImageService(NullLogger<ImageService>.Instance, fileService, config);

        using var sourceBitmap = new SKBitmap(96, 64);
        using (var canvas = new SKCanvas(sourceBitmap))
        {
            canvas.Clear(new SKColor(30, 64, 175));
        }

        using var sourceImage = SKImage.FromBitmap(sourceBitmap);
        using var pngData = sourceImage.Encode(SKEncodedImageFormat.Png, 100);
        await using var pngStream = new MemoryStream(pngData.ToArray());

        var resultUrl = await sut.ProcessAndSaveAsync(
            pngStream,
            "avatar.png",
            "coach-avatar",
            maxDimension: 48
        );

        resultUrl.Should().StartWith("/api/files/profile-images/avatar.webp");
        capturedWebp.Should().NotBeNull();
        capturedWebp!.Length.Should().BeGreaterThan(16);
        Encoding.ASCII.GetString(capturedWebp, 0, 4).Should().Be("RIFF");
        Encoding.ASCII.GetString(capturedWebp, 8, 4).Should().Be("WEBP");
    }

    [Fact]
    public async Task QuestPdf_WithBundledFonts_RendersArabicRtlAndReportPdfCleanly()
    {
        DocumentFontRegistry.EnsureInitialized();

        var rtlPdf = Document
            .Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(32);
                    page.ContentFromRightToLeft();
                    page.DefaultTextStyle(x =>
                        x.FontFamily(DocumentFontRegistry.ArabicFirstPdfFontFamilies).FontSize(12)
                    );

                    page.Content()
                        .Column(col =>
                        {
                            col.Spacing(8);
                            col.Item()
                                .Text("تقرير التحقق من الخطوط العربية — نادي الأهلي الرياضي")
                                .Bold()
                                .FontSize(16);
                            col.Item()
                                .Text(
                                    "SCRIPE Multi-Language PDF Rendering Verification (Inter + Cairo)"
                                )
                                .FontFamily(DocumentFontRegistry.DefaultPdfFontFamilies);
                        });
                });
            })
            .GeneratePdf();

        rtlPdf.Length.Should().BeGreaterThan(1000);
        Encoding.ASCII.GetString(rtlPdf, 0, 7).Should().Be("%PDF-1.");

        var renderer = new QuestPdfDocumentRenderer(new QrCodeGenerator());
        var model = CreateSampleAuditReportModel();
        var auditPdf = await renderer.RenderReportPdfAsync(
            model,
            DocumentBrandContext.CreateScripeDefault("en", "Al Ahly SC - النادي الأهلي")
        );

        auditPdf.Length.Should().BeGreaterThan(2000);
        Encoding.ASCII.GetString(auditPdf, 0, 7).Should().Be("%PDF-1.");
    }

    [Fact]
    public async Task ClosedXml_AdjustToContents_AndSpreadsheetStreamEngine_SucceedCleanly()
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("FontVerification");
        ws.Cell(1, 1).Value = "Full Name";
        ws.Cell(1, 2).Value = "الاسم الكامل";
        ws.Cell(2, 1).Value = "Seif Moustafa";
        ws.Cell(2, 2).Value = "سيف مصطفى — نادي الأهلي";

        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        var bytes = ms.ToArray();
        bytes.Length.Should().BeGreaterThan(1000);
        bytes[0].Should().Be(0x50); // 'P'
        bytes[1].Should().Be(0x4B); // 'K'

        var engine = new SpreadsheetStreamEngine();
        var reportBytes = await engine.WriteReportWorkbookAsync(
            CreateSampleAuditReportModel(),
            DocumentBrandContext.CreateScripeDefault("en", "Al Ahly SC - النادي الأهلي")
        );
        reportBytes.Length.Should().BeGreaterThan(2000);
        reportBytes[0].Should().Be(0x50);
        reportBytes[1].Should().Be(0x4B);

        using var docStream = new MemoryStream(reportBytes);
        using var doc = SpreadsheetDocument.Open(docStream, isEditable: false);
        new OpenXmlValidator().Validate(doc).Should().BeEmpty();
    }

    private static ReportDocumentModel CreateSampleAuditReportModel() =>
        new(
            ReportKey: "identity.audit-logs",
            ArtifactClass: DocumentArtifactClass.OperationalReport,
            Title: "Audit Trail & Security Telemetry Report",
            GeneratedAtUtc: new DateTime(2026, 12, 11, 14, 0, 0, DateTimeKind.Utc),
            Subtitle: "Total Events: 120 • Success Rate: 95.8%",
            CategoryBadge: "OPERATIONAL • AUDIT",
            ScopeBadgeLabel: "Al Ahly SC - النادي الأهلي",
            GeneratedByDisplay: "system-verifier",
            KpiCards:
            [
                new ReportKpiCard(
                    "Total Events",
                    "120",
                    "Success: 115 • Failed: 5",
                    NexusDocumentPalette.InfoHex,
                    true
                ),
                new ReportKpiCard(
                    "Success Rate",
                    "95.8%",
                    "Peak Hour: 14:00",
                    NexusDocumentPalette.SuccessHex,
                    true
                ),
            ],
            Charts:
            [
                new ReportChartModel(
                    Title: "Event Type Distribution",
                    Kind: ReportChartKind.Donut,
                    Points:
                    [
                        new ReportChartPoint("DATA_EXPORT", 60),
                        new ReportChartPoint("LOGIN_SUCCESS", 45),
                        new ReportChartPoint("LOGIN_FAILED", 15),
                    ]
                ),
                new ReportChartModel(
                    Title: "Daily Activity Trend",
                    Kind: ReportChartKind.Line,
                    Points:
                    [
                        new ReportChartPoint("12-09", 38, 2),
                        new ReportChartPoint("12-10", 48, 2),
                        new ReportChartPoint("12-11", 29, 1),
                    ],
                    PrimarySeriesLabel: "Success",
                    SecondarySeriesLabel: "Failure"
                ),
            ],
            Sections:
            [
                new ReportTableSection(
                    Title: "Audit Events",
                    Columns:
                    [
                        new ReportColumnSpec(
                            "timestamp",
                            "Timestamp (UTC)",
                            "الوقت",
                            ReportColumnKind.DateTime
                        ),
                        new ReportColumnSpec(
                            "eventType",
                            "Event Type",
                            "نوع الحدث",
                            ReportColumnKind.StatusBadge
                        ),
                        new ReportColumnSpec(
                            "endpoint",
                            "Endpoint",
                            "المسار",
                            ReportColumnKind.Text
                        ),
                        new ReportColumnSpec("username", "User", "المستخدم", ReportColumnKind.Text),
                    ],
                    Rows:
                    [
                        new Dictionary<string, string?>
                        {
                            ["timestamp"] = "2026-12-11 13:45:00",
                            ["eventType"] = "DATA_EXPORT",
                            ["endpoint"] = "/api/v1/data-transfer/export",
                            ["username"] = "admin@alahly.eg",
                        },
                    ]
                ),
            ]
        );
}
