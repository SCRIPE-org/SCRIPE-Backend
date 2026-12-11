using Core.Application.Abstractions;
using Core.Application.Documents;
using Core.Infrastructure.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Core.Infrastructure.Documents;

/// <summary>
/// Stateless QuestPDF document renderer producing Executive Reports, Operational Reports,
/// and Transactional Documents (Invoices, Payment Receipts, Payslips, Statements, Certificates)
/// using bundled <c>Inter</c> + <c>Cairo</c> fonts, full Arabic RTL layout, and WCAG-verified palettes.
/// </summary>
public sealed partial class QuestPdfDocumentRenderer
{
    private readonly IQrCodeGenerator _qrCodeGenerator;

    static QuestPdfDocumentRenderer()
    {
        DocumentFontRegistry.EnsureInitialized();
    }

    public QuestPdfDocumentRenderer(IQrCodeGenerator? qrCodeGenerator = null)
    {
        _qrCodeGenerator = qrCodeGenerator ?? new QrCodeGenerator();
    }

    /// <summary>
    /// Renders an executive or operational report model to PDF bytes.
    /// </summary>
    public Task<byte[]> RenderReportPdfAsync(
        ReportDocumentModel model,
        DocumentBrandContext brand,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(brand);
        ct.ThrowIfCancellationRequested();

        DocumentFontRegistry.EnsureInitialized();
        var palette = ResolvedDocumentPalette.Resolve(brand);
        var isOperational = model.ArtifactClass == DocumentArtifactClass.OperationalReport;

        var document = Document.Create(container =>
        {
            if (!isOperational)
            {
                container.Page(page =>
                {
                    ConfigurePage(page, palette, model.Orientation, margin: 28);
                    page.Header().Element(c => BuildExecutiveHeader(c, model, palette));
                    page.Content().Element(c => BuildExecutiveBody(c, model, palette));
                    page.Footer()
                        .Element(c => BuildStandardFooter(c, model.GeneratedAtUtc, palette));
                });
            }
            else
            {
                container.Page(page =>
                {
                    ConfigurePage(page, palette, model.Orientation, margin: 24);
                    page.Header().Element(c => BuildOperationalHeader(c, model, palette));
                    page.Content().Element(c => BuildOperationalBody(c, model, palette));
                    page.Footer()
                        .Element(c => BuildStandardFooter(c, model.GeneratedAtUtc, palette));
                });
            }
        });

        ct.ThrowIfCancellationRequested();
        return Task.FromResult(document.GeneratePdf());
    }

    /// <summary>
    /// Renders a transactional document (Invoice, PaymentReceipt, Payslip, Statement, Certificate) to PDF bytes.
    /// </summary>
    public Task<byte[]> RenderTransactionalPdfAsync(
        TransactionalDocumentModel model,
        DocumentBrandContext brand,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(brand);
        ct.ThrowIfCancellationRequested();

        DocumentFontRegistry.EnsureInitialized();
        var palette = ResolvedDocumentPalette.Resolve(brand);

        var orientation =
            model.Kind == TransactionalDocumentKind.Certificate
                ? DocumentOrientation.Landscape
                : DocumentOrientation.Portrait;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                ConfigurePage(
                    page,
                    palette,
                    orientation,
                    margin: model.Kind == TransactionalDocumentKind.Certificate ? 24 : 28
                );

                if (model.Kind == TransactionalDocumentKind.Certificate)
                {
                    page.Content().Element(c => BuildCertificateBody(c, model, palette));
                }
                else
                {
                    page.Header().Element(c => BuildTransactionalHeader(c, model, palette));
                    page.Content().Element(c => BuildTransactionalBody(c, model, palette));
                    page.Footer().Element(c => BuildStandardFooter(c, model.IssuedAtUtc, palette));
                }
            });
        });

        ct.ThrowIfCancellationRequested();
        return Task.FromResult(document.GeneratePdf());
    }

    private static void ConfigurePage(
        PageDescriptor page,
        ResolvedDocumentPalette palette,
        DocumentOrientation orientation,
        float margin
    )
    {
        page.Size(
            orientation == DocumentOrientation.Landscape ? PageSizes.A4.Landscape() : PageSizes.A4
        );
        page.Margin(margin);
        page.PageColor(Color.FromHex(NexusDocumentPalette.SurfaceWhiteHex));

        if (palette.IsRtl)
        {
            page.ContentFromRightToLeft();
        }

        var fontFamilies = palette.IsRtl
            ? DocumentFontRegistry.ArabicFirstPdfFontFamilies
            : DocumentFontRegistry.DefaultPdfFontFamilies;

        page.DefaultTextStyle(style =>
            style
                .FontSize(9)
                .FontFamily(fontFamilies)
                .FontColor(Color.FromHex(NexusDocumentPalette.TextPrimaryHex))
        );
    }

    private static void BuildBrandMark(RowDescriptor row, ResolvedDocumentPalette palette)
    {
        if (palette.ValidatedLogoBytes is { Length: > 0 } logoBytes)
        {
            row.AutoItem().Height(26).MaxWidth(96).AlignMiddle().Image(logoBytes).FitArea();
        }
        else if (palette.Mode == DocumentBrandingMode.ScripeDefault)
        {
            row.AutoItem()
                .AlignMiddle()
                .Background(Color.FromHex(NexusDocumentPalette.SignalLimeHex))
                .PaddingHorizontal(8)
                .PaddingVertical(4)
                .Text("SCRIPE")
                .Bold()
                .FontSize(10)
                .FontColor(Color.FromHex(NexusDocumentPalette.VoidHex));
        }
        else
        {
            // TenantWhiteLabel / CoBranded monogram fallback (zero SCRIPE branding in WhiteLabel)
            row.AutoItem()
                .Width(26)
                .Height(26)
                .Background(Color.FromHex(palette.AccentHex))
                .AlignCenter()
                .AlignMiddle()
                .Text(palette.Monogram)
                .Bold()
                .FontSize(10)
                .FontColor(Color.FromHex(palette.AccentInkHex));
        }

        row.RelativeItem()
            .PaddingHorizontal(8)
            .AlignMiddle()
            .Column(col =>
            {
                if (
                    palette.Mode == DocumentBrandingMode.ScripeDefault
                    && palette.DisplayName.Equals("SCRIPE", StringComparison.OrdinalIgnoreCase)
                )
                {
                    col.Item()
                        .Text(palette.IsRtl ? "منصة سكرايب" : "SCRIPE Platform")
                        .Bold()
                        .FontSize(10)
                        .FontColor(Color.FromHex(palette.PrimaryInkHex));
                }
                else
                {
                    col.Item()
                        .Text(palette.DisplayName)
                        .Bold()
                        .FontSize(10.5f)
                        .FontColor(Color.FromHex(palette.PrimaryInkHex));
                }
            });
    }

    private static void BuildStandardFooter(
        IContainer container,
        DateTime timestampUtc,
        ResolvedDocumentPalette palette
    )
    {
        container
            .PaddingTop(8)
            .BorderTop(0.75f)
            .BorderColor(Color.FromHex(NexusDocumentPalette.HairlineHex))
            .PaddingTop(5)
            .Row(row =>
            {
                row.RelativeItem()
                    .Text(text =>
                    {
                        if (!string.IsNullOrWhiteSpace(palette.FooterText))
                        {
                            text.Span(palette.FooterText)
                                .FontSize(7.5f)
                                .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                            text.Span("  •  ")
                                .FontSize(7.5f)
                                .FontColor(Color.FromHex(NexusDocumentPalette.HairlineHex));
                        }
                        else if (palette.ShowScripeMark)
                        {
                            var mark = palette.IsRtl
                                ? "تم الإنشاء بواسطة SCRIPE"
                                : (
                                    palette.Mode == DocumentBrandingMode.CoBranded
                                        ? "Powered by SCRIPE"
                                        : "Generated by SCRIPE"
                                );
                            text.Span(mark)
                                .FontSize(7.5f)
                                .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                            text.Span("  •  ")
                                .FontSize(7.5f)
                                .FontColor(Color.FromHex(NexusDocumentPalette.HairlineHex));
                        }
                        else
                        {
                            text.Span(palette.DisplayName)
                                .FontSize(7.5f)
                                .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                            text.Span("  •  ")
                                .FontSize(7.5f)
                                .FontColor(Color.FromHex(NexusDocumentPalette.HairlineHex));
                        }

                        text.Span(timestampUtc.ToString("yyyy-MM-dd HH:mm UTC"))
                            .FontSize(7.5f)
                            .FontColor(Color.FromHex(NexusDocumentPalette.TextFaintHex));
                    });

                row.AutoItem()
                    .AlignMiddle()
                    .Text(text =>
                    {
                        text.Span(palette.IsRtl ? "صفحة " : "Page ")
                            .FontSize(7.5f)
                            .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                        text.CurrentPageNumber()
                            .FontSize(7.5f)
                            .Bold()
                            .FontColor(Color.FromHex(NexusDocumentPalette.TextPrimaryHex));
                        text.Span(palette.IsRtl ? " من " : " of ")
                            .FontSize(7.5f)
                            .FontColor(Color.FromHex(NexusDocumentPalette.TextMutedHex));
                        text.TotalPages()
                            .FontSize(7.5f)
                            .Bold()
                            .FontColor(Color.FromHex(NexusDocumentPalette.TextPrimaryHex));
                    });
            });
    }

    private byte[]? TryGenerateQrPngBytes(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return null;
        }

        var dataUri = _qrCodeGenerator.GeneratePngDataUri(payload, pixelsPerModule: 4);
        const string prefix = "data:image/png;base64,";
        if (!dataUri.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Convert.FromBase64String(dataUri[prefix.Length..]);
    }
}
