using Core.Infrastructure.BackgroundJobs;
using Marketplace.Domain.Enums;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily SLA enforcement job for stale marketplace submissions.
/// Identifies submissions that have been in "Pending" status longer than the SLA threshold
/// (default: 7 days) and logs warnings for reviewer attention.
///
/// <para><b>Schedule:</b> Daily at 6:00 AM UTC.</para>
/// <para><b>SLA Threshold:</b> 7 days (configurable via appsettings override).</para>
/// </summary>
public class StaleSubmissionReminderJob(
    MarketplaceDbContext context,
    ILogger<StaleSubmissionReminderJob> logger
) : IAutoRegisteredJob
{
    /// <inheritdoc />
    public string JobId => "marketplace-stale-submission-reminder";

    /// <inheritdoc />
    public string CronExpression => "0 6 * * *"; // Daily at 06:00 UTC

    /// <summary>
    /// Number of days after which a pending submission is considered stale.
    /// </summary>
    private const int SlaThresholdDays = 7;

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-SlaThresholdDays);

        var rawSubmissions = await context
            .AppSubmissions.Where(s => s.Status == SubmissionStatus.Submitted)
            .Where(s => !s.IsDeleted)
            .Where(s => s.CreatedAt <= cutoffDate)
            .Select(s => new
            {
                s.Id,
                AppName = s.AppListing != null ? s.AppListing.Name : "Unknown",
                DeveloperName = s.AppListing != null && s.AppListing.DeveloperProfile != null
                    ? s.AppListing.DeveloperProfile.DeveloperName
                    : "Unknown",
                s.CreatedAt,
            })
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        var staleSubmissions = rawSubmissions
            .Select(s => new
            {
                s.Id,
                s.AppName,
                s.DeveloperName,
                s.CreatedAt,
                DaysStale = (int)(now - s.CreatedAt).TotalDays,
            })
            .ToList();

        if (staleSubmissions.Count > 0)
        {
            foreach (var submission in staleSubmissions)
            {
                logger.LogWarning(
                    "Stale submission detected: {SubmissionId} for app '{AppName}' by '{Developer}' — pending for {Days} days (SLA: {SLA} days)",
                    submission.Id,
                    submission.AppName,
                    submission.DeveloperName,
                    submission.DaysStale,
                    SlaThresholdDays
                );
            }

            logger.LogWarning(
                "Total stale submissions exceeding {SLA}-day SLA: {Count}",
                SlaThresholdDays,
                staleSubmissions.Count
            );
        }
        else
        {
            logger.LogInformation(
                "No stale submissions found — all within {SLA}-day SLA",
                SlaThresholdDays
            );
        }
    }
}
