using Compliance.Domain.Interfaces;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Polling job that finds pending compliance reports and marks them ready.
/// </summary>
public class ReportGenerationJob(
    IComplianceReportRepository reportRepo,
    IComplianceUnitOfWork uow,
    ILogger<ReportGenerationJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-report-generation";
    public string CronExpression => "*/2 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var pendingReports = await reportRepo.GetPendingReportsAsync(ct);

        if (pendingReports.Count == 0)
            return;

        logger.LogInformation("[{JobId}] Processing {Count} pending reports", JobId, pendingReports.Count);

        foreach (var report in pendingReports)
        {
            try
            {
                report.IsReady = true;
                report.GeneratedAt = DateTime.UtcNow;
                reportRepo.Update(report);

                logger.LogInformation("[{JobId}] Report {Id} marked ready", JobId, report.Id);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[{JobId}] Failed to process report {Id}", JobId, report.Id);
            }
        }

        await uow.SaveChangesAsync(ct);
    }
}
