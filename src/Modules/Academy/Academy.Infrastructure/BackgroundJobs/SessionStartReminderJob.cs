using Academy.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Academy.Infrastructure.BackgroundJobs;

/// <summary>
/// Background job that runs every minute to sweep scheduled training sessions
/// and send authoritative start reminders 15 minutes before session start UTC.
/// </summary>
[JobOwnership("Academy")]
public sealed class SessionStartReminderJob : IAutoRegisteredJob
{
    private readonly ISessionLifecycleNotificationService _notificationService;
    private readonly ILogger<SessionStartReminderJob> _logger;

    public SessionStartReminderJob(
        ISessionLifecycleNotificationService notificationService,
        ILogger<SessionStartReminderJob> logger
    )
    {
        _notificationService = notificationService;
        _logger = logger;
    }

    public string JobId => "academy-session-start-reminders";

    public string CronExpression => "* * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        try
        {
            var sent = await _notificationService.ProcessDueRemindersAsync(null, ct);
            if (sent > 0)
            {
                _logger.LogInformation("Dispatched {Count} session start reminders", sent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing session start reminder background job");
        }
    }
}
