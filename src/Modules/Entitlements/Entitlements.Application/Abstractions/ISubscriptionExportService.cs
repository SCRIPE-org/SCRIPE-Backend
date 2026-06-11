
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Service for generating professional subscription export documents (Excel, CSV, PDF).
/// </summary>
public interface ISubscriptionExportService
{
    /// <summary>
    /// Generate a professional Excel workbook (.xlsx) with ClosedXML:
    /// Sheet 1: Summary (KPIs, distributions) | Sheet 2: Subscription Data.
    /// </summary>
    Task<byte[]> GenerateExcelAsync(SubscriptionExportData data, CancellationToken ct = default);

    /// <summary>
    /// Generate a CSV file with proper RFC 4180 escaping and UTF-8 BOM.
    /// </summary>
    Task<byte[]> GenerateCsvAsync(SubscriptionExportData data, CancellationToken ct = default);

    /// <summary>
    /// Generate a professional PDF report (HTML-based for browser print).
    /// </summary>
    Task<byte[]> GeneratePdfAsync(SubscriptionExportData data, CancellationToken ct = default);

    /// <summary>
    /// Generate a professional subscription receipt/invoice PDF for a single tenant.
    /// Shows plan base price, override line items, promotion discount, and total.
    /// </summary>
    Task<byte[]> GenerateReceiptPdfAsync(
        SubscriptionReceiptData data,
        CancellationToken ct = default
    );
}
