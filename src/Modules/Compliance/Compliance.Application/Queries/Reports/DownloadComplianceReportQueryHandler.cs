using System.Text;
using System.Text.Json;
using Compliance.Application.DTOs;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// All format-building logic belongs here — NOT in the controller.
/// Controller responsibility: send query, return File(result). Nothing else.
/// </summary>
public sealed class DownloadComplianceReportQueryHandler(
    IComplianceReportRepository reportRepo,
    ICurrentUser? currentUser = null,
    IPermissionChecker? permissionChecker = null,
    IIdEncryptionService? idEncryption = null
)
    : IRequestHandler<DownloadComplianceReportQuery, Result<ReportFileDownload>>
{
    public async Task<Result<ReportFileDownload>> Handle(
        DownloadComplianceReportQuery request,
        CancellationToken ct
    )
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
            return Result.Failure<ReportFileDownload>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.")
            );

        if (
            !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermission("compliance_reports.view")
        )
        {
            return Result.Failure<ReportFileDownload>(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Missing required permission: compliance_reports.view."
                )
            );
        }

        var report = await reportRepo.GetByIdAsync(request.ReportId, ct);
        if (report is null)
            return Result.Failure<ReportFileDownload>(Error.NotFound("Report not found"));

        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

        if (report.TenantId is null)
        {
            if (!isPlatformCaller)
            {
                return Result.Failure<ReportFileDownload>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "Platform-wide compliance reports are restricted to platform administrators."
                    )
                );
            }
        }
        else
        {
            var reportTenantId = report.TenantId.Value;
            if (!isPlatformCaller)
            {
                var callerTenantId =
                    currentUser.EffectiveTenantId
                    ?? currentUser.ClaimTenantId
                    ?? currentUser.TenantId
                    ?? Guid.Empty;
                if (callerTenantId != reportTenantId)
                {
                    return Result.Failure<ReportFileDownload>(
                        Error.Forbidden(
                            ErrorCodes.Forbidden,
                            "You do not have access to this tenant's compliance report."
                        )
                    );
                }
            }

            if (
                permissionChecker is not null
                && !await permissionChecker.CanAccessTenantAsync(reportTenantId, ct)
            )
            {
                return Result.Failure<ReportFileDownload>(
                    Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "You do not have access to this tenant's compliance report."
                    )
                );
            }
        }

        if (!report.IsReady)
            // Conflict (not Validation): the request itself is well-formed — the resource just
            // isn't in the right state yet. The controller relies on ErrorType.Conflict -> 409
            // so the frontend can distinguish "still generating, retry" from a real failure.
            return Result.Failure<ReportFileDownload>(
                Error.Conflict("Report is not yet ready. Please wait for generation to complete.")
            );

        var now = DateTime.UtcNow;
        var baseName = $"compliance-report-{report.ReportType}-{now:yyyyMMdd}";
        var tenantId =
            report.TenantId is { } ownerTenantId && idEncryption is not null
                ? idEncryption.Encrypt(ownerTenantId)
                : (report.TenantId.HasValue ? request.TenantIdEncrypted : string.Empty);

        return request.Format.ToLowerInvariant() switch
        {
            "json" => Result.Success(BuildJsonDownload(report, tenantId, now, baseName)),
            "xlsx" => Result.Success(BuildXlsxDownload(report, tenantId, now, baseName)),
            "pdf" => Result.Success(BuildPdfDownload(report, tenantId, now, baseName)),
            _ => Result.Success(BuildCsvDownload(report, tenantId, now, baseName)),
        };
    }

    // ── Format Builders ─────────────────────────────────────────────────────────
    // Private to this handler — contained in the application layer where it belongs.

    private static ReportFileDownload BuildCsvDownload(
        ComplianceReport report,
        string tenantId,
        DateTime now,
        string baseName
    )
    {
        var csv =
            "ReportId,ReportType,Title,Regulation,PeriodStart,PeriodEnd,GeneratedAt,ExportedAt,TenantId\n"
            + string.Join(
                ',',
                EscapeCsvCell(report.Id.ToString()),
                EscapeCsvCell(report.ReportType),
                EscapeCsvCell(report.Title),
                EscapeCsvCell(report.RegulationProfile?.Code),
                EscapeCsvCell(report.PeriodStart?.ToString("yyyy-MM-dd")),
                EscapeCsvCell(report.PeriodEnd?.ToString("yyyy-MM-dd")),
                EscapeCsvCell(report.GeneratedAt?.ToString("O")),
                EscapeCsvCell(now.ToString("O")),
                EscapeCsvCell(tenantId)
            );
        return new ReportFileDownload(Encoding.UTF8.GetBytes(csv), "text/csv", $"{baseName}.csv");
    }

    private static ReportFileDownload BuildJsonDownload(
        ComplianceReport report,
        string tenantId,
        DateTime now,
        string baseName
    )
    {
        var summary = new
        {
            reportId = report.Id,
            reportType = report.ReportType,
            title = report.Title,
            regulation = report.RegulationProfile?.Code,
            periodStart = report.PeriodStart,
            periodEnd = report.PeriodEnd,
            generatedAt = report.GeneratedAt,
            exportedAt = now,
            tenantId,
            status = "Ready",
            note = "This is an MVP data export. Full rich data is planned for a future release.",
        };
        var json = JsonSerializer.Serialize(
            summary,
            new JsonSerializerOptions { WriteIndented = true }
        );
        return new ReportFileDownload(
            Encoding.UTF8.GetBytes(json),
            "application/json",
            $"{baseName}.json"
        );
    }

    private static ReportFileDownload BuildXlsxDownload(
        ComplianceReport report,
        string tenantId,
        DateTime now,
        string baseName
    )
    {
        // MVP: Tab-separated values exported as .tsv (honest MIME type).
        // Full OpenXML binary generation with ClosedXML is planned for a future release.
        var tsv =
            "Field\tValue\n"
            + $"Report ID\t{NeutralizeTsvCell(report.Id.ToString())}\n"
            + $"Report Type\t{NeutralizeTsvCell(report.ReportType)}\n"
            + $"Title\t{NeutralizeTsvCell(report.Title)}\n"
            + $"Regulation\t{NeutralizeTsvCell(report.RegulationProfile?.Code)}\n"
            + $"Period Start\t{report.PeriodStart:yyyy-MM-dd}\n"
            + $"Period End\t{report.PeriodEnd:yyyy-MM-dd}\n"
            + $"Generated At\t{report.GeneratedAt:O}\n"
            + $"Exported At\t{now:O}\n"
            + $"Tenant ID\t{NeutralizeTsvCell(tenantId)}\n"
            + "Status\tReady\n"
            + "Note\tMVP export — full XLSX with OpenXML charts is planned.";
        return new ReportFileDownload(
            Encoding.UTF8.GetBytes(tsv),
            "text/tab-separated-values",
            $"{baseName}.tsv"
        );
    }

    private static string EscapeCsvCell(string? value)
    {
        var safe = CsvFormulaGuard.Neutralize(value ?? string.Empty);
        return $"\"{safe.Replace("\"", "\"\"")}\"";
    }

    private static string NeutralizeTsvCell(string? value)
    {
        var cleaned = (value ?? string.Empty)
            .Replace('\t', ' ')
            .Replace('\r', ' ')
            .Replace('\n', ' ');
        return CsvFormulaGuard.Neutralize(cleaned);
    }

    private static ReportFileDownload BuildPdfDownload(
        ComplianceReport report,
        string tenantId,
        DateTime now,
        string baseName
    )
    {
        // MVP: Plain text summary exported as .txt (honest MIME type).
        // Full PDF generation with iText/branding/charts is planned for a future release.
        var text =
            "═══════════════════════════════════════════════════════\n"
            + "  SCRIPE — Compliance Report\n"
            + "═══════════════════════════════════════════════════════\n\n"
            + $"  Report ID:     {report.Id}\n"
            + $"  Report Type:   {report.ReportType}\n"
            + $"  Title:         {report.Title}\n"
            + $"  Regulation:    {report.RegulationProfile?.Code}\n"
            + $"  Period:        {report.PeriodStart:yyyy-MM-dd} — {report.PeriodEnd:yyyy-MM-dd}\n"
            + $"  Generated At:  {report.GeneratedAt:O}\n"
            + $"  Exported At:   {now:O}\n"
            + $"  Tenant ID:     {tenantId}\n\n"
            + "───────────────────────────────────────────────────────\n"
            + "  Note: This is an MVP text export.\n"
            + "  Full PDF generation with branding, charts, and\n"
            + "  detailed data tables is planned for a future release.\n"
            + "═══════════════════════════════════════════════════════\n";
        return new ReportFileDownload(
            Encoding.UTF8.GetBytes(text),
            "text/plain",
            $"{baseName}.txt"
        );
    }
}
