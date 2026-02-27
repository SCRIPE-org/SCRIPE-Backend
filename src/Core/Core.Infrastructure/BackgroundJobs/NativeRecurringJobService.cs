using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NCrontab;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Native .NET BackgroundService that runs recurring jobs using a timer loop.
/// Zero external dependencies — uses built-in IHostedService.
///
/// Suitable for development and simple deployments.
/// NOT persistent — if the app restarts, scheduled state is lost.
/// </summary>
public sealed class NativeRecurringJobService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<NativeRecurringJobService> _logger;
    private readonly TimeSpan _tickInterval = TimeSpan.FromSeconds(60);

    public NativeRecurringJobService(
        IServiceProvider serviceProvider,
        ILogger<NativeRecurringJobService> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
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
                if (!IsDue(job.CronExpression, now))
                    continue;

                _logger.LogInformation("[NativeJobService] Executing job: {JobId}", job.JobId);
                await job.ExecuteAsync(ct);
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
    /// Check if a CRON expression is due within the current minute.
    /// </summary>
    private static bool IsDue(string cronExpression, DateTime now)
    {
        try
        {
            var schedule = CrontabSchedule.Parse(cronExpression);
            var next = schedule.GetNextOccurrence(now.AddMinutes(-1));
            return next <= now;
        }
        catch
        {
            return false;
        }
    }
}
