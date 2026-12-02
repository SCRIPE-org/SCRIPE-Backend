using Core.Domain.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Hard-deletes terminal SignupSessions (Consumed | Failed | Abandoned) older than the retention window.
///
/// SignupSession is ephemeral auth data (NOT AuditableEntity) and must be hard-deleted
/// after the retention window to keep the table lean and prevent stale ref reuse.
///
/// Schedule: hourly (can be overridden via appsettings.json BackgroundJobs.Jobs.identity-signup-session-cleanup)
/// Default retention: 7 days (Signup:SessionRetentionDays)
/// </summary>
[JobOwnership("Identity")]
public class SignupSessionCleanupJob(
    ISignupSessionRepository sessions,
    IConfiguration configuration,
    ILogger<SignupSessionCleanupJob> logger
) : IAutoRegisteredJob
{
    /// <inheritdoc />
    public string JobId => "identity-signup-session-cleanup";

    /// <inheritdoc />
    public string CronExpression => "0 * * * *"; // Every hour

    /// <inheritdoc />
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var retentionDays = configuration.GetValue<int>("Signup:SessionRetentionDays", 7);
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

        var terminal = await sessions.GetTerminalOlderThanAsync(cutoff, ct);
        if (terminal.Count == 0)
        {
            logger.LogDebug(
                "SignupSessionCleanupJob: no terminal sessions older than {Days} days",
                retentionDays
            );
            return;
        }

        var deleted = 0;
        foreach (var session in terminal)
        {
            await sessions.HardDeleteAsync(session.Id, ct);
            deleted++;
        }

        logger.LogInformation(
            "SignupSessionCleanupJob: hard-deleted {Count} terminal signup sessions older than {Days} days",
            deleted,
            retentionDays
        );
    }
}
