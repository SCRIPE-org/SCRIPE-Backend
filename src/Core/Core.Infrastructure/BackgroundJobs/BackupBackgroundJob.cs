using Core.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Scheduled backup job — runs daily at 2:00 AM UTC.
/// Creates full database backups for all configured modules
/// and cleans up old backups beyond retention period.
/// </summary>
public sealed class BackupBackgroundJob : RecurringJobBase
{
    private readonly IBackupService _backupService;
    private readonly IConfiguration _configuration;

    public BackupBackgroundJob(
        IBackupService backupService,
        IConfiguration configuration,
        ILogger<BackupBackgroundJob> logger
    )
        : base(logger)
    {
        _backupService = backupService;
        _configuration = configuration;
    }

    public override string JobId => "nexora-database-backup";

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        // ── Step 1: Create backups ──
        Logger.LogInformation("[Backup] Starting full database backup for all modules");
        var results = await _backupService.CreateAllBackupsAsync(ct: ct);

        var succeeded = results.Count(r => r.Success);
        var failed = results.Count(r => !r.Success);

        Logger.LogInformation(
            "[Backup] Completed: {Succeeded} succeeded, {Failed} failed",
            succeeded,
            failed
        );

        foreach (var result in results.Where(r => !r.Success))
        {
            Logger.LogError(
                "[Backup] Failed for {Module}: {Error}",
                result.ModuleName,
                result.ErrorMessage
            );
        }

        // ── Step 2: Cleanup old backups ──
        var retentionDays = _configuration.GetValue("Backup:RetentionDays", 30);
        var retentionPeriod = TimeSpan.FromDays(retentionDays);

        Logger.LogInformation(
            "[Backup] Cleaning up backups older than {Days} days",
            retentionDays
        );
        var deleted = await _backupService.CleanupOldBackupsAsync(retentionPeriod, ct);

        Logger.LogInformation("[Backup] Deleted {Count} old backup files", deleted);
    }
}
