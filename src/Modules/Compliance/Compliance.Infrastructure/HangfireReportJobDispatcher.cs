using Compliance.Application.Abstractions;
using Compliance.Infrastructure.BackgroundJobs;
using Hangfire;

namespace Compliance.Infrastructure;

/// <summary>
/// Hangfire-backed implementation of IReportJobDispatcher.
/// Uses the static BackgroundJob.Enqueue which properly serializes the job expression.
/// </summary>
public class HangfireReportJobDispatcher : IReportJobDispatcher
{
    public void EnqueueReportGeneration(Guid reportId)
        => BackgroundJob.Enqueue<ReportGenerationJob>(job => job.ProcessAsync(reportId));
}
