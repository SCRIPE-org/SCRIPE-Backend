using Microsoft.Extensions.Options;

namespace DataTransfer.Application.Configuration;

/// <summary>
/// Configurable thresholds, concurrency limits, heartbeat intervals, and per-artifact-class
/// retention TTLs for DataTransfer's Data Exchange, Reporting, and Governance pipelines.
/// Bound from the <c>DataTransfer</c> configuration section.
/// </summary>
public sealed class DataTransferOptions
{
    /// <summary>Configuration section key (<c>DataTransfer</c>).</summary>
    public const string SectionName = "DataTransfer";

    /// <summary>Maximum import rows executed synchronously when background mode is not requested.</summary>
    public int SyncImportMaxRows { get; set; } = 250;

    /// <summary>Maximum import rows permitted for synchronous one-time password onboarding.</summary>
    public int OneTimePasswordSyncMaxRows { get; set; } = 100;

    /// <summary>Maximum rows committed per import chunk transaction.</summary>
    public int ImportChunkSize { get; set; } = 250;

    /// <summary>Soft synchronous export threshold aligned with background job guidance.</summary>
    public int SyncExportMaxRows { get; set; } = 5_000;

    /// <summary>Hard upper row cap streamed in a single entity export.</summary>
    public int MaxExportRows { get; set; } = 50_000;

    /// <summary>Maximum report rows rendered synchronously before spilling to async job execution.</summary>
    public int SyncReportMaxRows { get; set; } = 500;

    /// <summary>Hard upper row cap passed to <c>IReportDatasetProvider</c>.</summary>
    public int MaxReportRows { get; set; } = 50_000;

    /// <summary>Maximum concurrent background workers running in <c>DataTransferImmediateWorker</c>.</summary>
    public int MaxConcurrentWorkers { get; set; } = 4;

    /// <summary>Maximum concurrent background jobs permitted simultaneously for a single tenant.</summary>
    public int MaxConcurrentWorkersPerTenant { get; set; } = 1;

    /// <summary>Maximum execution timeout in seconds for a single queued job before cancellation.</summary>
    public int ExecutionTimeoutSeconds { get; set; } = 600;

    /// <summary>Minimum elapsed seconds between progress/liveness heartbeat updates on streaming jobs.</summary>
    public int HeartbeatIntervalSeconds { get; set; } = 15;

    /// <summary>Row/batch interval between heartbeat and DB cancellation checks during export streaming.</summary>
    public int HeartbeatBatchInterval { get; set; } = 250;

    /// <summary>Inactivity timeout in minutes before an un-heartbeated running job is recovered as orphaned.</summary>
    public int OrphanJobTimeoutMinutes { get; set; } = 10;

    /// <summary>Retention window in hours for abandoned upload staging blobs.</summary>
    public double StagingRetentionHours { get; set; } = 2.0;

    /// <summary>Retention window in hours for generated entity export artifacts.</summary>
    public double ExportRetentionHours { get; set; } = 24.0;

    /// <summary>Retention window in hours for generated asynchronous report artifacts.</summary>
    public double ReportRetentionHours { get; set; } = 24.0;

    /// <summary>Retention window in hours for Data Subject Request export packages.</summary>
    public double DsrRetentionHours { get; set; } = 72.0;

    /// <summary>Retention window in hours for rejected-row diagnostic workbooks.</summary>
    public double RejectedWorkbookRetentionHours { get; set; } = 24.0;

    /// <summary>Cache duration in minutes for resolved per-tenant branding contexts.</summary>
    public int BrandContextCacheMinutes { get; set; } = 15;
}

/// <summary>
/// Validates <see cref="DataTransferOptions"/> bounds at startup and option reload.
/// </summary>
public sealed class DataTransferOptionsValidator : IValidateOptions<DataTransferOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, DataTransferOptions options)
    {
        if (options is null)
            return ValidateOptionsResult.Fail("DataTransferOptions must not be null.");

        List<string>? errors = null;

        if (options.SyncImportMaxRows <= 0)
            (errors ??= []).Add("SyncImportMaxRows must be greater than 0.");
        if (options.OneTimePasswordSyncMaxRows <= 0)
            (errors ??= []).Add("OneTimePasswordSyncMaxRows must be greater than 0.");
        if (options.ImportChunkSize is < 1 or > 5_000)
            (errors ??= []).Add("ImportChunkSize must be between 1 and 5000.");
        if (options.SyncExportMaxRows <= 0)
            (errors ??= []).Add("SyncExportMaxRows must be greater than 0.");
        if (options.MaxExportRows < options.SyncExportMaxRows)
            (errors ??= []).Add("MaxExportRows must be >= SyncExportMaxRows.");
        if (options.SyncReportMaxRows <= 0)
            (errors ??= []).Add("SyncReportMaxRows must be greater than 0.");
        if (options.MaxReportRows < options.SyncReportMaxRows)
            (errors ??= []).Add("MaxReportRows must be >= SyncReportMaxRows.");
        if (options.MaxConcurrentWorkers is < 1 or > 64)
            (errors ??= []).Add("MaxConcurrentWorkers must be between 1 and 64.");
        if (
            options.MaxConcurrentWorkersPerTenant < 1
            || options.MaxConcurrentWorkersPerTenant > options.MaxConcurrentWorkers
        )
            (errors ??= []).Add(
                "MaxConcurrentWorkersPerTenant must be between 1 and MaxConcurrentWorkers."
            );
        if (options.ExecutionTimeoutSeconds is < 10 or > 86_400)
            (errors ??= []).Add("ExecutionTimeoutSeconds must be between 10 and 86400.");
        if (options.HeartbeatIntervalSeconds is < 1 or > 300)
            (errors ??= []).Add("HeartbeatIntervalSeconds must be between 1 and 300.");
        if (options.HeartbeatBatchInterval is < 1 or > 10_000)
            (errors ??= []).Add("HeartbeatBatchInterval must be between 1 and 10000.");
        if (options.OrphanJobTimeoutMinutes is < 1 or > 1_440)
            (errors ??= []).Add("OrphanJobTimeoutMinutes must be between 1 and 1440.");

        ValidatePositiveHours(
            options.StagingRetentionHours,
            nameof(options.StagingRetentionHours),
            ref errors
        );
        ValidatePositiveHours(
            options.ExportRetentionHours,
            nameof(options.ExportRetentionHours),
            ref errors
        );
        ValidatePositiveHours(
            options.ReportRetentionHours,
            nameof(options.ReportRetentionHours),
            ref errors
        );
        ValidatePositiveHours(
            options.DsrRetentionHours,
            nameof(options.DsrRetentionHours),
            ref errors
        );
        ValidatePositiveHours(
            options.RejectedWorkbookRetentionHours,
            nameof(options.RejectedWorkbookRetentionHours),
            ref errors
        );

        if (options.BrandContextCacheMinutes is < 0 or > 1_440)
            (errors ??= []).Add("BrandContextCacheMinutes must be between 0 and 1440.");

        return errors is null ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private static void ValidatePositiveHours(double value, string field, ref List<string>? errors)
    {
        if (value <= 0 || double.IsNaN(value) || double.IsInfinity(value))
            (errors ??= []).Add($"{field} must be a finite positive number of hours.");
    }
}
