using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Quartz.NET IJob adapter that wraps an IAutoRegisteredJob.
/// This bridges Quartz's IJob interface with the auto-registered job contract.
///
/// The job type is resolved from DI at execution time via the JobDataMap.
/// </summary>
public sealed partial class QuartzRecurringJobAdapter : IJob
{
    public const string JobTypeKey = "RecurringJobType";

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<QuartzRecurringJobAdapter> _logger;

    public QuartzRecurringJobAdapter(
        IServiceProvider serviceProvider,
        ILogger<QuartzRecurringJobAdapter> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async ValueTask Execute(
        IJobExecutionContext context,
        CancellationToken cancellationToken = default
    )
    {
        var jobTypeName = context.MergedJobDataMap.GetString(JobTypeKey);
        if (string.IsNullOrEmpty(jobTypeName))
        {
            LogNoJobType(_logger);
            return;
        }

        var jobType = Type.GetType(jobTypeName);
        if (jobType is null)
        {
            LogCannotResolveType(_logger, jobTypeName);
            return;
        }

        using var scope = _serviceProvider.CreateScope();
        var job = scope.ServiceProvider.GetService(jobType) as IAutoRegisteredJob;

        if (job is null)
        {
            LogCannotResolveJob(_logger, jobTypeName);
            return;
        }

        var jobId = job.JobId;
        LogExecutingJob(_logger, jobId);

        try
        {
            using var _ = RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                $"QuartzRecurringJobAdapter:{jobId}"
            );
            await job.ExecuteAsync(context.CancellationToken);
            LogCompletedJob(_logger, jobId);
        }
        catch (Exception ex)
        {
            LogJobFailed(_logger, ex, jobId);
            throw new JobExecutionException(ex) { RefireImmediately = false };
        }
    }

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "[QuartzAdapter] No job type specified in JobDataMap"
    )]
    private static partial void LogNoJobType(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "[QuartzAdapter] Could not resolve type: {TypeName}"
    )]
    private static partial void LogCannotResolveType(ILogger logger, string typeName);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "[QuartzAdapter] Could not resolve IAutoRegisteredJob for type: {TypeName}"
    )]
    private static partial void LogCannotResolveJob(ILogger logger, string typeName);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[QuartzAdapter] Executing job: {JobId}"
    )]
    private static partial void LogExecutingJob(ILogger logger, string jobId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[QuartzAdapter] Completed job: {JobId}"
    )]
    private static partial void LogCompletedJob(ILogger logger, string jobId);

    [LoggerMessage(Level = LogLevel.Error, Message = "[QuartzAdapter] Job {JobId} failed")]
    private static partial void LogJobFailed(ILogger logger, Exception ex, string jobId);

    #endregion
}
