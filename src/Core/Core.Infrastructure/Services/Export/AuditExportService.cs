using Core.Application.Abstractions;
using Core.Application.DTOs;

namespace Core.Infrastructure.Services.Export;

/// <summary>
/// Main export service that delegates to format-specific implementations.
/// Implements IExportService for DI.
/// </summary>
public sealed class AuditExportService : IExportService
{
    private readonly ExcelExportService _excelService = new();
    private readonly PdfExportService _pdfService = new();
    private readonly CsvExportService _csvService = new();

    // ── Full Audit Report ──────────────────────────────────────────

    public Task<byte[]> GenerateExcelReportAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _excelService.GenerateExcelReportAsync(data, ct);

    [Obsolete]
    public Task<byte[]> GeneratePdfReportAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _pdfService.GeneratePdfReportAsync(data, ct);

    public Task<byte[]> GenerateCsvAsync(AuditExportData data, CancellationToken ct = default) =>
        _csvService.GenerateCsvAsync(data, ct);

    // ── Overview Report ────────────────────────────────────────────

    public Task<byte[]> GenerateOverviewExcelAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _excelService.GenerateOverviewExcelAsync(data, ct);

    [Obsolete]
    public Task<byte[]> GenerateOverviewPdfAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _pdfService.GenerateOverviewPdfAsync(data, ct);

    // ── Analytics Report ───────────────────────────────────────────

    public Task<byte[]> GenerateAnalyticsExcelAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _excelService.GenerateAnalyticsExcelAsync(data, ct);

    [Obsolete]
    public Task<byte[]> GenerateAnalyticsPdfAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _pdfService.GenerateAnalyticsPdfAsync(data, ct);

    // ── Security Report ────────────────────────────────────────────

    public Task<byte[]> GenerateSecurityExcelAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _excelService.GenerateSecurityExcelAsync(data, ct);

    [Obsolete]
    public Task<byte[]> GenerateSecurityPdfAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _pdfService.GenerateSecurityPdfAsync(data, ct);
}
