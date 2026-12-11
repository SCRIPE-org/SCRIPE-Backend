namespace DataTransfer.Application.Abstractions;

/// <summary>
/// Bounded/unbounded in-process wakeup signal that triggers immediate processing
/// of newly queued Data Exchange and Report jobs without waiting for the 1-minute sweep.
/// </summary>
public interface IDataTransferJobWakeupSignal
{
    /// <summary>
    /// Enqueues a job identifier for immediate background execution.
    /// </summary>
    void Signal(Guid jobId);

    /// <summary>
    /// Enqueues a job identifier scoped to <paramref name="tenantId"/> so per-tenant fairness
    /// scheduling prevents one large tenant batch from starving other tenants.
    /// </summary>
    void Signal(Guid jobId, Guid? tenantId) => Signal(jobId);

    /// <summary>
    /// Awaits the next queued job identifier until cancellation.
    /// </summary>
    ValueTask<Guid> WaitNextAsync(CancellationToken ct);
}

/// <summary>
/// Cooperative in-process cancellation registry for running Data Exchange and Report jobs.
/// </summary>
public interface IDataTransferCancellationRegistry
{
    /// <summary>
    /// Registers a linked cancellation token for an actively running job.
    /// </summary>
    CancellationToken RegisterJob(Guid jobId, CancellationToken hostToken);

    /// <summary>
    /// Requests cooperative cancellation of a currently running job.
    /// </summary>
    bool RequestCancel(Guid jobId);

    /// <summary>
    /// Unregisters and disposes the linked token source once a job reaches a terminal state.
    /// </summary>
    void UnregisterJob(Guid jobId);

    /// <summary>
    /// Returns whether the specified job is currently active in this worker instance.
    /// </summary>
    bool IsJobActive(Guid jobId) => false;
}
