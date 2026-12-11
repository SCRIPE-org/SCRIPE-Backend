using System.Text;
using System.Text.Json;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Infrastructure.DataExchange;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Core.Infrastructure.Documents;

/// <summary>
/// Core-internal stateless <see cref="IDocumentRenderEngine"/> uniting QuestPDF, SkiaSharp,
/// CsvHelper, and OpenXML SAX streaming engines under canonical Nexus and tenant-branding rules.
/// </summary>
public sealed class DocumentRenderEngine : IDocumentRenderEngine
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly QuestPdfDocumentRenderer _pdfRenderer;
    private readonly SpreadsheetStreamEngine _spreadsheetEngine;

    public DocumentRenderEngine(
        QuestPdfDocumentRenderer pdfRenderer,
        SpreadsheetStreamEngine spreadsheetEngine
    )
    {
        _pdfRenderer = pdfRenderer ?? throw new ArgumentNullException(nameof(pdfRenderer));
        _spreadsheetEngine = spreadsheetEngine
            ?? throw new ArgumentNullException(nameof(spreadsheetEngine));
    }

    /// <inheritdoc />
    public async Task<GeneratedDocumentFile> RenderReportAsync(
        ReportDocumentModel model,
        DocumentBrandContext brand,
        CoreDocumentFormat format,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(brand);
        ct.ThrowIfCancellationRequested();

        var safeSlug = SanitizeFileSlug(model.ReportKey);
        var stamp = model.GeneratedAtUtc.ToString("yyyyMMdd-HHmm");

        switch (format)
        {
            case CoreDocumentFormat.Pdf:
            {
                var bytes = await _pdfRenderer.RenderReportPdfAsync(model, brand, ct);
                return new GeneratedDocumentFile(
                    bytes,
                    "application/pdf",
                    $"{safeSlug}_{stamp}.pdf"
                );
            }

            case CoreDocumentFormat.Xlsx:
            {
                var bytes = await _spreadsheetEngine.WriteReportWorkbookAsync(model, brand, ct);
                return new GeneratedDocumentFile(
                    bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"{safeSlug}_{stamp}.xlsx"
                );
            }

            case CoreDocumentFormat.Csv:
            case CoreDocumentFormat.Tsv:
            {
                var delimiter = format == CoreDocumentFormat.Tsv ? "\t" : ",";
                var ext = format == CoreDocumentFormat.Tsv ? "tsv" : "csv";
                var mime =
                    format == CoreDocumentFormat.Tsv ? "text/tab-separated-values" : "text/csv";
                var primarySection = model.Sections?.FirstOrDefault();
                var cols = primarySection?.Columns ?? [];
                var headers = cols.Select(c =>
                        brand.IsRtl && !string.IsNullOrWhiteSpace(c.HeaderAr)
                            ? c.HeaderAr
                            : c.HeaderEn
                    )
                    .ToList();
                var keys = cols.Select(c => c.Key).ToList();
                var rows = primarySection?.Rows ?? [];
                var bytes = await ScripeCsvWriter.WriteBytesAsync(
                    delimiter,
                    headers,
                    keys,
                    rows,
                    ct: ct
                );
                return new GeneratedDocumentFile(
                    bytes,
                    $"{mime}; charset=utf-8",
                    $"{safeSlug}_{stamp}.{ext}"
                );
            }

            case CoreDocumentFormat.Json:
            {
                var json = JsonSerializer.Serialize(model, JsonOptions);
                var bytes = Encoding.UTF8.GetBytes(json);
                return new GeneratedDocumentFile(
                    bytes,
                    "application/json; charset=utf-8",
                    $"{safeSlug}_{stamp}.json"
                );
            }

            default:
                throw new NotSupportedException($"Unsupported report format '{format}'.");
        }
    }

    /// <inheritdoc />
    public async Task<GeneratedDocumentFile> RenderTransactionalDocumentAsync(
        TransactionalDocumentModel model,
        DocumentBrandContext brand,
        CoreDocumentFormat format = CoreDocumentFormat.Pdf,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(brand);
        ct.ThrowIfCancellationRequested();

        if (format != CoreDocumentFormat.Pdf)
        {
            throw new NotSupportedException(
                $"Transactional document rendering supports PDF only (requested '{format}')."
            );
        }

        var bytes = await _pdfRenderer.RenderTransactionalPdfAsync(model, brand, ct);
        var kindSlug = model.Kind.ToString().ToLowerInvariant();
        var docSlug = SanitizeFileSlug(model.DocumentNumber);
        return new GeneratedDocumentFile(bytes, "application/pdf", $"{kindSlug}_{docSlug}.pdf");
    }

    /// <inheritdoc />
    public Task RenderStyledSpreadsheetAsync(
        Stream output,
        CoreDocumentFormat format,
        string sheetName,
        IReadOnlyList<DataExchangeColumnDescriptor> columns,
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> rows,
        DocumentBrandContext brand,
        string? entityKey = null,
        string? schemaFingerprint = null,
        IReadOnlyList<ReportKpiCard>? summaryKpis = null,
        CancellationToken ct = default
    ) =>
        _spreadsheetEngine.WriteStyledDataWorkbookAsync(
            output,
            format,
            sheetName,
            columns,
            rows,
            brand,
            entityKey,
            schemaFingerprint,
            summaryKpis,
            ct
        );

    private static string SanitizeFileSlug(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "document";
        }

        var sb = new StringBuilder(value.Length);
        foreach (var ch in value.Trim())
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_')
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
            else if (ch is '.' or ' ' or '/')
            {
                sb.Append('-');
            }
        }

        return sb.Length == 0 ? "document" : sb.ToString();
    }
}
