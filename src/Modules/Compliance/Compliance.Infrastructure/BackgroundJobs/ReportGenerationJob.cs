using Compliance.Application.Abstractions;
using Compliance.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Hangfire background job that finalizes an asynchronous compliance report.
/// Enqueued by GenerateComplianceReportCommand after saving the report record.
///
/// MVP implementation: marks the report Ready immediately (no file generation).
/// Future: generate actual PDF/CSV snapshot and upload to blob storage.
/// </summary>
public class ReportGenerationJob(
    IComplianceReportRepository reportRepo,
    IComplianceUnitOfWork uow,
    ILogger<ReportGenerationJob> logger)
{
    /// <summary>
    /// Process the report: mark it as Ready so the frontend stops polling.
    /// Called by Hangfire with the report ID immediately after command saves the record.
    /// </summary>
    public async Task ProcessAsync(Guid reportId)
    {
        logger.LogInformation("[compliance-report-generation] Starting report {ReportId}", reportId);

        var report = await reportRepo.GetByIdAsync(reportId);
        if (report is null)
        {
            logger.LogWarning("[compliance-report-generation] Report {ReportId} not found — skipping", reportId);
            return;
        }

        if (report.IsReady)
        {
            logger.LogInformation("[compliance-report-generation] Report {ReportId} already ready — skipping", reportId);
            return;
        }

        // ── TODO (Phase 2): Generate real snapshot ────────────────────────────
        // 1. Query live data for the report type (DSR list, consent audit, etc.)
        // 2. Serialize to JSON/CSV
        // 3. Upload to Azure Blob / local storage
        // 4. Set report.FileUrl = uploadedUrl
        // ─────────────────────────────────────────────────────────────────────

        report.IsReady = true;
        report.GeneratedAt = DateTime.UtcNow;
        // FileUrl will be set when real storage is implemented;
        // for now the /reports/{id}/download endpoint serves live data.

        reportRepo.Update(report);
        await uow.SaveChangesAsync();

        logger.LogInformation("[compliance-report-generation] Report {ReportId} marked Ready at {Time}",
            reportId, report.GeneratedAt);
    }
}
