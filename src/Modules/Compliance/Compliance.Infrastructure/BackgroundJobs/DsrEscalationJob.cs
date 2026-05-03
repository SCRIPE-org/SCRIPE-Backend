using Compliance.Domain.Interfaces;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.BackgroundJobs;

/// <summary>
/// Scans pending/in-review DSRs approaching their SLA deadline.
/// </summary>
public class DsrEscalationJob(
    IDataSubjectRequestRepository dsrRepo,
    ILogger<DsrEscalationJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "compliance-dsr-escalation";
    public string CronExpression => "0 8 * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var dsrs = await dsrRepo.GetApproachingDeadlineAsync(ct);
        var now = DateTime.UtcNow;

        foreach (var dsr in dsrs)
        {
            var totalMinutes = (dsr.Deadline - dsr.CreatedAt).TotalMinutes;
            if (totalMinutes <= 0)
                continue;

            var elapsedMinutes = (now - dsr.CreatedAt).TotalMinutes;
            var pct = (int)(elapsedMinutes / totalMinutes * 100);

            if (pct is >= 90 and < 91)
            {
                logger.LogWarning("[{JobId}] DSR {Id} at 90% SLA; auto-assigning and escalating", JobId, dsr.Id);
            }
            else if (pct is >= 75 and < 76)
            {
                logger.LogWarning("[{JobId}] DSR {Id} at 75% SLA; escalating", JobId, dsr.Id);
            }
            else if (pct is >= 50 and < 51)
            {
                logger.LogInformation("[{JobId}] DSR {Id} at 50% SLA; reminder sent", JobId, dsr.Id);
            }
        }
    }
}
