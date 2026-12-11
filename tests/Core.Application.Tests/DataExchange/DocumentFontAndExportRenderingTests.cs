using System.Text;
using AstraFlow.Assertions;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Services;
using Core.Infrastructure.Services.Export;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using SkiaSharp;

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
    public void ChartRenderer_RendersValidPngWithoutNativeLeaksOrExceptions()
    {
        var pieData = new List<(string Label, double Value)>
        {
            ("Login", 120),
            ("Export", 45),
            ("تصدير البيانات", 30),
        };
        var barData = new List<(string Label, double Value)>
        {
            ("Admin", 50),
            ("مدير", 35),
            ("Coach", 20),
        };
        var lineData = new List<(DateTime Date, double Success, double Failure)>
        {
            (new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), 42, 3),
            (new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc), 58, 1),
            (new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc), 64, 2),
        };

        for (var i = 0; i < 50; i++)
        {
            var piePng = ChartRenderer.RenderPieChart(pieData);
            var barPng = ChartRenderer.RenderBarChart(barData, title: "نشاط المستخدمين - Activity");
            var linePng = ChartRenderer.RenderLineChart(lineData);

            piePng.Take(8).Should().Equal(PngMagic);
            barPng.Take(8).Should().Equal(PngMagic);
            linePng.Take(8).Should().Equal(PngMagic);
        }

        ChartRenderer.RenderPieChart(pieData, width: 0, height: 100).Should().BeEmpty();
        ChartRenderer.RenderBarChart(barData, width: 100, height: 0).Should().BeEmpty();
        ChartRenderer.RenderLineChart(lineData, width: -1, height: 100).Should().BeEmpty();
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
    public async Task QuestPdf_WithBundledFonts_RendersArabicRtlAndAuditPdfCleanly()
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

        var pdfExportService = new PdfExportService();
        var auditData = CreateSampleAuditData();
        var auditPdf = await pdfExportService.GeneratePdfReportAsync(auditData);

        auditPdf.Length.Should().BeGreaterThan(2000);
        Encoding.ASCII.GetString(auditPdf, 0, 7).Should().Be("%PDF-1.");
    }

    [Fact]
    public async Task ClosedXml_AdjustToContents_AndExcelExportService_SucceedCleanly()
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

        var excelService = new ExcelExportService();
        var reportBytes = await excelService.GenerateExcelReportAsync(CreateSampleAuditData());
        reportBytes.Length.Should().BeGreaterThan(2000);
        reportBytes[0].Should().Be(0x50);
        reportBytes[1].Should().Be(0x4B);
    }

    private static AuditExportData CreateSampleAuditData() =>
        new()
        {
            GeneratedAt = new DateTime(2026, 12, 11, 14, 0, 0, DateTimeKind.Utc),
            GeneratedBy = "system-verifier",
            TenantName = "Al Ahly SC - النادي الأهلي",
            TotalEvents = 120,
            SuccessCount = 115,
            FailureCount = 5,
            UniqueUsers = 18,
            UniqueIPs = 12,
            PeakHour = "14:00",
            EventDistribution =
            [
                new EventTypeDistribution("DATA_EXPORT", 60, 50.0),
                new EventTypeDistribution("LOGIN_SUCCESS", 45, 37.5),
                new EventTypeDistribution("LOGIN_FAILED", 15, 12.5),
            ],
            DailyActivity =
            [
                new DailyActivityPoint(
                    new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc),
                    40,
                    38,
                    2
                ),
                new DailyActivityPoint(
                    new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
                    50,
                    48,
                    2
                ),
                new DailyActivityPoint(
                    new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc),
                    30,
                    29,
                    1
                ),
            ],
            TopUsers = [new TopUserEntry("admin@alahly.eg", 45, 1)],
            TopIPs = [new TopIPEntry("198.51.100.10", 45, 1, "admin@alahly.eg")],
            SecurityEvents =
            [
                new SecurityEventEntry(
                    "LOGIN_FAILED",
                    5,
                    new DateTime(2026, 12, 11, 13, 30, 0, DateTimeKind.Utc)
                ),
            ],
            Rows =
            [
                new AuditExportRow(
                    Guid.NewGuid(),
                    "DATA_EXPORT",
                    "POST",
                    "/api/v1/data-transfer/export",
                    "Player",
                    "enc_001",
                    "admin@alahly.eg",
                    true,
                    "198.51.100.10",
                    true,
                    null,
                    new DateTime(2026, 12, 11, 13, 45, 0, DateTimeKind.Utc),
                    null
                ),
            ],
        };
}
