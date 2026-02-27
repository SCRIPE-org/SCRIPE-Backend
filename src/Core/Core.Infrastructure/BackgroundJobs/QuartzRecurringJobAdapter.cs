using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Quartz.NET IJob adapter that wraps an IAutoRegisteredJob.
/// This bridges Quartz's IJob interface with our IRecurringJob pattern.
///
/// The job type is resolved from DI at execution time via the JobDataMap.
/// </summary>
public sealed class QuartzRecurringJobAdapter : IJob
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

    public async Task Execute(IJobExecutionContext context)
    {
        var jobTypeName = context.MergedJobDataMap.GetString(JobTypeKey);
        if (string.IsNullOrEmpty(jobTypeName))
        {
            _logger.LogError("[QuartzAdapter] No job type specified in JobDataMap");
            return;
        }

        var jobType = Type.GetType(jobTypeName);
        if (jobType is null)
        {
            _logger.LogError("[QuartzAdapter] Could not resolve type: {TypeName}", jobTypeName);
            return;
        }

        using var scope = _serviceProvider.CreateScope();
        var job = scope.ServiceProvider.GetService(jobType) as IRecurringJob;

        if (job is null)
        {
            _logger.LogError(
                "[QuartzAdapter] Could not resolve IRecurringJob for type: {TypeName}",
                jobTypeName
            );
            return;
        }

        var jobId = (job as IAutoRegisteredJob)?.JobId ?? jobTypeName;
        _logger.LogInformation("[QuartzAdapter] Executing job: {JobId}", jobId);

        try
        {
            await job.ExecuteAsync(context.CancellationToken);
            _logger.LogInformation("[QuartzAdapter] Completed job: {JobId}", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[QuartzAdapter] Job {JobId} failed", jobId);
            throw new JobExecutionException(ex, refireImmediately: false);
        }
    }
}
