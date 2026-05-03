using Compliance.Application.Abstractions;
using Compliance.Infrastructure.BackgroundJobs;
using Core.Application.Abstractions;

namespace Compliance.Infrastructure;

/// <summary>
/// Report job dispatcher that uses the centralized IBackgroundJobService.
/// Respects appsettings.json "BackgroundJobs:UseHangfire" config:
///   - UseHangfire=true → Hangfire-persisted job (survives restarts)
///   - UseHangfire=false → In-memory background execution (dev/simple deployments)
///
/// No direct Hangfire dependency — fully provider-agnostic.
/// </summary>
public class ReportJobDispatcher(IBackgroundJobService jobService) : IReportJobDispatcher
{
    public void EnqueueReportGeneration(Guid reportId)
    {
        // The Expression<Func<T, Task>> form tells the provider to resolve
        // ReportGenerationJob from DI at execution time, then call ProcessAsync.
        jobService.Enqueue<ReportGenerationJob>(job => job.ProcessAsync(reportId));
    }
}
