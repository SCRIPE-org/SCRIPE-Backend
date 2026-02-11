using Core.Application.DTOs;

namespace Core.Application.Abstractions;

/// <summary>
/// Service for generating professional export documents (Excel, PDF, CSV).
/// Provides both full audit reports and page-specific reports.
/// </summary>
public interface IExportService
{
    // ── Full Audit Report (used by Audit page export) ──────────────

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

    // ── Overview Report (KPI summary only) ─────────────────────────

    /// <summary>
    /// Overview Excel: single sheet with KPIs, event distribution, and daily trend.
    /// </summary>
    Task<byte[]> GenerateOverviewExcelAsync(AuditExportData data, CancellationToken ct = default);

    /// <summary>
    /// Overview PDF: cover page + KPI dashboard. No raw audit data.
    /// </summary>
    Task<byte[]> GenerateOverviewPdfAsync(AuditExportData data, CancellationToken ct = default);

    // ── Analytics Report (trends, distributions, top users) ────────

    /// <summary>
    /// Analytics Excel: Summary KPIs, Daily Activity Trend, Event Distribution, Top Users.
    /// </summary>
    Task<byte[]> GenerateAnalyticsExcelAsync(AuditExportData data, CancellationToken ct = default);

    /// <summary>
    /// Analytics PDF: charts for activity trends, distribution, top users.
    /// </summary>
    Task<byte[]> GenerateAnalyticsPdfAsync(AuditExportData data, CancellationToken ct = default);

    // ── Security Report (threats, blocked IPs, failed logins) ──────

    /// <summary>
    /// Security Excel: Threat summary, security events, top blocked IPs.
    /// </summary>
    Task<byte[]> GenerateSecurityExcelAsync(AuditExportData data, CancellationToken ct = default);

    /// <summary>
    /// Security PDF: threat analysis with security event tables and IP charts.
    /// </summary>
    Task<byte[]> GenerateSecurityPdfAsync(AuditExportData data, CancellationToken ct = default);
}
