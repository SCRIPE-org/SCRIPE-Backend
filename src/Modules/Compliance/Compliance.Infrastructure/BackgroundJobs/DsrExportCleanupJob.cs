using Compliance.Domain.Interfaces;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Purges export files older than 24 hours and clears their DSR URLs.
/// </summary>
public class DsrExportCleanupJob(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow,
    IConfiguration configuration,
    ILogger<DsrExportCleanupJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-dsr-export-cleanup";
    public string CronExpression => "0 1 * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var hours = configuration.GetValue<int>("Compliance:DsrExportCleanupHours", 24);
        var threshold = DateTime.UtcNow.AddHours(-hours);
        var expired = await dsrRepo.GetExpiredExportsAsync(threshold, ct);

        foreach (var dsr in expired)
        {
            dsr.ExportFileUrl = null;
            dsr.ExportDataJson = null;
            dsrRepo.Update(dsr);
        }

        await uow.SaveChangesAsync(ct);
        logger.LogInformation(
            "[{JobId}] Cleaned {Count} expired export files",
            JobId,
            expired.Count
        );
    }
}
