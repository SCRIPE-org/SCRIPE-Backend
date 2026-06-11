
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Service for generating professional analytics export documents (Excel, CSV, PDF).
/// </summary>
public interface IAnalyticsExportService
{
    /// <summary>
    /// Generate an Excel workbook (.xlsx) with analytics data:
    /// Sheet 1: Overview KPIs | Sheet 2: MRR Movement | Sheet 3: Cohort Retention | Sheet 4: Health Scores.
    /// </summary>
    Task<byte[]> GenerateExcelAsync(AnalyticsExportData data, CancellationToken ct = default);

    /// <summary>
    /// Generate a CSV file with overview + MRR movement data.
    /// </summary>
    Task<byte[]> GenerateCsvAsync(AnalyticsExportData data, CancellationToken ct = default);

    /// <summary>
    /// Generate a professional PDF report with all analytics sections.
    /// </summary>
    Task<byte[]> GeneratePdfAsync(AnalyticsExportData data, CancellationToken ct = default);
}
