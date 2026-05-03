namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Per-job settings from appsettings.json.
/// Config path: "BackgroundJobs:Jobs:{JobId}".
/// </summary>
public class RecurringJobSettings
{
    /// <summary>Whether the job is enabled. Null uses the job default.</summary>
    public bool? Enabled { get; set; }

    /// <summary>CRON expression override. Null uses the job default.</summary>
    public string? CronExpression { get; set; }
}
