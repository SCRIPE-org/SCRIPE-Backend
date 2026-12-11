namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Internal background-execution dispatch contract implemented by <see cref="ReportOrchestrator"/>
/// so <see cref="DataTransfer.Infrastructure.BackgroundJobs.DataTransferImmediateWorker"/> and
/// <see cref="DataTransfer.Infrastructure.BackgroundJobs.DataTransferJobProcessorJob"/> can execute
/// queued report jobs without creating circular dependencies with <see cref="DataExchangeOrchestrator"/>.
/// </summary>
internal interface IReportJobRunner
{
    /// <summary>
    /// Executes a single queued report job under its captured actor/tenant snapshot.
    /// </summary>
    Task<bool> ProcessSingleReportJobAsync(Guid jobId, CancellationToken ct = default);

    /// <summary>
    /// Sweeps and executes pending queued report jobs during periodic background recovery.
    /// </summary>
    Task<int> ProcessPendingReportJobsAsync(CancellationToken ct = default);
}
