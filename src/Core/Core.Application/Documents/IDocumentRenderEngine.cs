using Core.Application.DataExchange;

namespace Core.Application.Documents;

/// <summary>
/// Core-internal stateless rendering contract consumed exclusively by DataTransfer infrastructure
/// to produce PDF reports, transactional PDFs, and styled/streaming spreadsheets.
/// </summary>
public interface IDocumentRenderEngine
{
    /// <summary>
    /// Renders a structured executive or operational report into the requested format (<c>Pdf</c>, <c>Xlsx</c>, <c>Csv</c>, <c>Tsv</c>, or <c>Json</c>).
    /// </summary>
    Task<GeneratedDocumentFile> RenderReportAsync(
        ReportDocumentModel model,
        DocumentBrandContext brand,
        DocumentFormat format,
        CancellationToken ct = default
    );

    /// <summary>
    /// Renders a transactional document (invoice, receipt, payslip, statement, certificate).
    /// </summary>
    Task<GeneratedDocumentFile> RenderTransactionalDocumentAsync(
        TransactionalDocumentModel model,
        DocumentBrandContext brand,
        DocumentFormat format = DocumentFormat.Pdf,
        CancellationToken ct = default
    );

    /// <summary>
    /// Streams a styled structured data export (<c>Xlsx</c>, <c>Csv</c>, or <c>Tsv</c>) with optional
    /// localized headers, hidden <c>_scripe_meta</c> round-trip metadata, and optional summary KPIs.
    /// </summary>
    Task RenderStyledSpreadsheetAsync(
        Stream output,
        DocumentFormat format,
        string sheetName,
        IReadOnlyList<DataExchangeColumnDescriptor> columns,
        IAsyncEnumerable<IReadOnlyDictionary<string, string?>> rows,
        DocumentBrandContext brand,
        string? entityKey = null,
        string? schemaFingerprint = null,
        IReadOnlyList<ReportKpiCard>? summaryKpis = null,
        CancellationToken ct = default
    );
}
