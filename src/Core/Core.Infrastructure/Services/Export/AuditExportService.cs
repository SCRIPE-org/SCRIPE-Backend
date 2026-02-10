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

    public Task<byte[]> GenerateExcelReportAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _excelService.GenerateExcelReportAsync(data, ct);

    public Task<byte[]> GeneratePdfReportAsync(
        AuditExportData data,
        CancellationToken ct = default
    ) => _pdfService.GeneratePdfReportAsync(data, ct);

    public Task<byte[]> GenerateCsvAsync(AuditExportData data, CancellationToken ct = default) =>
        _csvService.GenerateCsvAsync(data, ct);
}
