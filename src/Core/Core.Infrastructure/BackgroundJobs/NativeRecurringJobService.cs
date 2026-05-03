using Core.Infrastructure.BackgroundJobs;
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
public sealed class NativeRecurringJobService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NativeRecurringJobService> _logger;
    private readonly TimeSpan _tickInterval;
    private readonly Dictionary<string, DateTime> _lastRunOccurrences = new(StringComparer.OrdinalIgnoreCase);

    public NativeRecurringJobService(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<NativeRecurringJobService> logger
    )
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;

        var pollingSeconds = configuration.GetValue("BackgroundJobs:PollingIntervalSeconds", 60);
        _tickInterval = TimeSpan.FromSeconds(pollingSeconds);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "[NativeJobService] Started — checking recurring jobs every {Interval}s",
            _tickInterval.TotalSeconds
        );

        // Wait a bit on startup so DI is fully ready
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunDueJobsAsync(stoppingToken);
            await Task.Delay(_tickInterval, stoppingToken);
        }

        _logger.LogInformation("[NativeJobService] Stopped");
    }

    private async Task RunDueJobsAsync(CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var now = DateTime.UtcNow;

        // Discover all IAutoRegisteredJob implementations
        var jobs = scope.ServiceProvider.GetServices<IAutoRegisteredJob>();

        foreach (var job in jobs)
        {
            try
            {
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

                _logger.LogInformation("[NativeJobService] Executing job: {JobId}", job.JobId);
                await job.ExecuteAsync(ct);
                _lastRunOccurrences[job.JobId] = dueOccurrence.Value;
                _logger.LogInformation("[NativeJobService] Completed job: {JobId}", job.JobId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[NativeJobService] Job {JobId} failed", job.JobId);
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
}
