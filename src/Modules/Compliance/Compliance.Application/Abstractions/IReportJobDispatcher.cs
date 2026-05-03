namespace Compliance.Application.Abstractions;

/// <summary>
/// Abstraction for dispatching background report generation jobs.
/// Implemented by Infrastructure using Hangfire — keeps Application layer
/// free of Hangfire dependencies.
/// </summary>
public interface IReportJobDispatcher
{
    /// <summary>Enqueue a job to process (finalize) a compliance report.</summary>
    void EnqueueReportGeneration(Guid reportId);
}
