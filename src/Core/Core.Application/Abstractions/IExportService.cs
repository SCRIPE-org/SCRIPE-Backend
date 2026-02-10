using Core.Application.DTOs;

namespace Core.Application.Abstractions;

/// <summary>
/// Service for generating professional export documents (Excel, PDF, CSV).
/// </summary>
public interface IExportService
{
    /// <summary>
    /// Generate a professional Excel workbook (.xlsx) with multiple sheets:
    /// Executive Summary, Audit Data, Security Analysis.
    /// </summary>
    Task<byte[]> GenerateExcelReportAsync(AuditExportData data, CancellationToken ct = default);

    /// <summary>
    /// Generate a professional PDF report with cover page, charts, data tables,
    /// and security summary.
    /// </summary>
    Task<byte[]> GeneratePdfReportAsync(AuditExportData data, CancellationToken ct = default);

    /// <summary>
    /// Generate a CSV file with proper RFC 4180 escaping and UTF-8 BOM.
    /// </summary>
    Task<byte[]> GenerateCsvAsync(AuditExportData data, CancellationToken ct = default);
}
