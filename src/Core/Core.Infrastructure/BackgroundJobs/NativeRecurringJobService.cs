using System.Linq;
using System.Reflection;
using Core.Application.Abstractions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NCrontab;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Native .NET BackgroundService that runs recurring jobs using a timer loop.
/// Zero external dependencies — uses built-in IHostedService.
///
/// Discovers all IAutoRegisteredJob implementations from DI and checks their
/// CRON schedules on each tick. Respects config overrides from appsettings.json:
///
///   "BackgroundJobs": {
///     "Jobs": {
///       "{JobId}": { "Enabled": false, "CronExpression": "0 5 * * *" }
///     }
///   }
///
/// Suitable for development and simple deployments.
/// NOT persistent — if the app restarts, scheduled state is lost.
/// </summary>
public sealed partial class NativeRecurringJobService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NativeRecurringJobService> _logger;
    private readonly IDistributedLock _distributedLock;
    private readonly TimeSpan _tickInterval;
    private readonly Dictionary<string, DateTime> _lastRunOccurrences = new(
        StringComparer.OrdinalIgnoreCase
    );

    public NativeRecurringJobService(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<NativeRecurringJobService> logger,
        IDistributedLock distributedLock
    )
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
        _distributedLock = distributedLock;

        var pollingSeconds = configuration.GetValue("BackgroundJobs:PollingIntervalSeconds", 60);
        _tickInterval = TimeSpan.FromSeconds(pollingSeconds);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(_logger, _tickInterval.TotalSeconds);

        // Wait a bit on startup so DI is fully ready
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunDueJobsAsync(stoppingToken);
            await Task.Delay(_tickInterval, stoppingToken);
        }

        LogStopped(_logger);
    }

    private async Task RunDueJobsAsync(CancellationToken ct)
    {
        var rawModuleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
        if (string.Equals(rawModuleName, "Gateway", StringComparison.OrdinalIgnoreCase))
        {
            return; // Gateway runs nothing
        }

        var isMonolith = string.IsNullOrEmpty(rawModuleName);
        var activeServices = new List<string>();

        if (!isMonolith)
        {
            var servicesSection = _configuration.GetSection(
                $"Architecture:ServerRoles:{rawModuleName}:Services"
            );
            if (servicesSection.Exists())
            {
                activeServices.AddRange(servicesSection.GetChildren().Select(s => s.Value!));
            }
            else
            {
                activeServices.Add(rawModuleName);
                if (
                    string.Equals(rawModuleName, "Identity", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rawModuleName, "Auth", StringComparison.OrdinalIgnoreCase)
                )
                {
                    activeServices.Add("Identity");
                    activeServices.Add("Entitlements");
                }
            }
        }

        using var scope = _serviceProvider.CreateScope();
        var now = DateTime.UtcNow;

        // Discover all IAutoRegisteredJob implementations
        var jobs = scope.ServiceProvider.GetServices<IAutoRegisteredJob>();

        foreach (var job in jobs)
        {
            try
            {
                var jobType = job.GetType();
                var ownership = jobType.GetCustomAttribute<JobOwnershipAttribute>();

                if (ownership != null && !isMonolith)
                {
                    var isOwned = ownership.AllowedModules.Any(m =>
                        activeServices.Contains(m, StringComparer.OrdinalIgnoreCase)
                    );
                    if (!isOwned)
                    {
                        continue; // Skip job not owned by this server role / microservice
                    }
                }

                // Resolve effective settings (config override → job default)
                var (enabled, cron) = ResolveJobSettings(job);

                if (!enabled)
                    continue;

                var dueOccurrence = GetDueOccurrence(cron, now);
                if (dueOccurrence is null)
                    continue;

                if (
                    _lastRunOccurrences.TryGetValue(job.JobId, out var lastRun)
                    && lastRun == dueOccurrence.Value
                )
                    continue;

                LogExecutingJob(_logger, job.JobId);

                // Acquire distributed lock to ensure single execution in multi-replica environments
                var lockKey = $"job:{job.JobId}:lock";
                await using var lockHandle = await _distributedLock.TryAcquireAsync(
                    lockKey,
                    TimeSpan.FromMinutes(10),
                    ct
                );
                if (lockHandle != null)
                {
                    using var _ = RlsElevationScope.BeginAmbient(
                        RlsElevationReason.BackgroundJob,
                        $"NativeRecurringJobService:{job.JobId}"
                    );
                    await job.ExecuteAsync(ct);
                    _lastRunOccurrences[job.JobId] = dueOccurrence.Value;
                    LogCompletedJob(_logger, job.JobId);
                }
                else
                {
                    _logger.LogDebug(
                        "[NativeJobService] Job {JobId} is already running on another instance. Skipping.",
                        job.JobId
                    );
                }
            }
            catch (Exception ex)
            {
                LogJobFailed(_logger, ex, job.JobId);
                // Continue with other jobs — don't let one failure stop all
            }
        }
    }

    /// <summary>
    /// Resolve effective settings for a job:
    /// 1. Check appsettings.json "BackgroundJobs:Jobs:{JobId}" for overrides
    /// 2. Fall back to the job's own defaults (CronExpression, Enabled)
    /// </summary>
    private (bool Enabled, string CronExpression) ResolveJobSettings(IAutoRegisteredJob job)
    {
        var section = _configuration.GetSection($"BackgroundJobs:Jobs:{job.JobId}");
        var settings = section.Get<RecurringJobSettings>();

        var enabled = settings?.Enabled ?? job.Enabled;
        var cron = settings?.CronExpression ?? job.CronExpression;

        return (enabled, cron);
    }

    /// <summary>
    /// Check if a CRON expression is due within the current minute.
    /// </summary>
    private static DateTime? GetDueOccurrence(string cronExpression, DateTime now)
    {
        try
        {
            var schedule = CrontabSchedule.Parse(cronExpression);
            var next = schedule.GetNextOccurrence(now.AddMinutes(-1));
            return next <= now ? next : null;
        }
        catch
        {
            return null;
        }
    }

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[NativeJobService] Started — checking recurring jobs every {Interval}s"
    )]
    private static partial void LogStarted(ILogger logger, double interval);

    [LoggerMessage(Level = LogLevel.Information, Message = "[NativeJobService] Stopped")]
    private static partial void LogStopped(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[NativeJobService] Executing job: {JobId}"
    )]
    private static partial void LogExecutingJob(ILogger logger, string jobId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[NativeJobService] Completed job: {JobId}"
    )]
    private static partial void LogCompletedJob(ILogger logger, string jobId);

    [LoggerMessage(Level = LogLevel.Error, Message = "[NativeJobService] Job {JobId} failed")]
    private static partial void LogJobFailed(ILogger logger, Exception ex, string jobId);

    #endregion
}
