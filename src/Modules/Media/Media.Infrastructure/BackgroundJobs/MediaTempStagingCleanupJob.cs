using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Media.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically removes abandoned chunked-upload staging directories older than 24 hours.
/// </summary>
public sealed class MediaTempStagingCleanupJob(ILogger<MediaTempStagingCleanupJob> logger)
    : IAutoRegisteredJob
{
    private static readonly TimeSpan StagingRetention = TimeSpan.FromHours(24);

    /// <inheritdoc />
    public string JobId => "media-temp-staging-cleanup";

    /// <inheritdoc />
    public string CronExpression => "0 * * * *";

    /// <inheritdoc />
    public Task ExecuteAsync(CancellationToken ct = default)
    {
        var tempRoot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "temp");
        if (!Directory.Exists(tempRoot))
        {
            return Task.CompletedTask;
        }

        var cutoffUtc = DateTime.UtcNow.Subtract(StagingRetention);
        var deletedCount = 0;

        foreach (var sessionDir in Directory.EnumerateDirectories(tempRoot))
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                var latestActivityUtc = Directory.GetLastWriteTimeUtc(sessionDir);
                foreach (var entry in Directory.EnumerateFiles(sessionDir))
                {
                    var fileWriteUtc = File.GetLastWriteTimeUtc(entry);
                    if (fileWriteUtc > latestActivityUtc)
                    {
                        latestActivityUtc = fileWriteUtc;
                    }
                }

                if (latestActivityUtc >= cutoffUtc)
                {
                    continue;
                }

                Directory.Delete(sessionDir, recursive: true);
                deletedCount++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(
                    ex,
                    "Failed to purge expired media upload staging directory {SessionDir}",
                    sessionDir
                );
            }
        }

        if (deletedCount > 0)
        {
            logger.LogInformation(
                "Purged {Count} expired media upload staging directories.",
                deletedCount
            );
        }

        return Task.CompletedTask;
    }
}
