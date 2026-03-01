using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily background job that sends trial notification emails at each stage.
/// Scans all trialing subscriptions and sends stage-appropriate emails.
///
/// Timeline:
///   Day 0:   Trial starts → Welcome email
///   Day 7:   Midpoint → "How's your trial going?" email
///   Day 11:  3 days remaining → Warning email
///   Day 13:  Last day → Urgent notification
///   Day 14:  Trial expires (handled by SubscriptionReconciliationJob)
///   Day 47:  30 days post-expiry → Re-engagement email (optional)
///
/// De-duplication: Each notification is tracked in TrialNotification table.
/// Schedule: runs daily at 3:00 AM UTC (after SubscriptionReconciliationJob at 2:00 AM).
/// </summary>
public sealed class TrialNotificationJob : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TrialNotificationJob> _logger;

    // Notification stages: (Stage name, days from trial start, requires trial still active)
    private static readonly (
        string Stage,
        int DaysFromStart,
        bool RequiresActiveTrialing
    )[] Stages =
    [
        ("Welcome", 0, true),
        ("Midpoint", 7, true),
        ("3DaysLeft", 11, true),
        ("LastDay", 13, true),
        ("Expired", 14, false),
        ("ReEngagement", 47, false),
    ];

    public TrialNotificationJob(
        IServiceProvider serviceProvider,
        ILogger<TrialNotificationJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("TrialNotificationJob started. Waiting for first cycle...");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Calculate delay until next 3:00 AM UTC
                var now = DateTime.UtcNow;
                var next3am = now.Date.AddHours(3);
                if (next3am <= now)
                    next3am = next3am.AddDays(1);

                var delay = next3am - now;
                _logger.LogDebug("TrialNotificationJob: sleeping {Delay} until next run", delay);
                await Task.Delay(delay, stoppingToken);

                await ProcessNotificationsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("TrialNotificationJob stopping (cancellation requested).");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "TrialNotificationJob failed. Will retry next cycle.");
                await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
            }
        }
    }

    private async Task ProcessNotificationsAsync(CancellationToken ct)
    {
        _logger.LogInformation("TrialNotificationJob: starting daily notification scan...");

        using var scope = _serviceProvider.CreateScope();
        var subscriptionRepo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var notificationRepo =
            scope.ServiceProvider.GetRequiredService<ITrialNotificationRepository>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

        // 1. Process active trialing subscriptions
        var activeTrials = await subscriptionRepo.GetTrialSubscriptionsAsync(ct);
        var now = DateTime.UtcNow;
        var sentCount = 0;

        foreach (var sub in activeTrials)
        {
            sentCount += await ProcessSubscriptionStagesAsync(
                sub,
                now,
                notificationRepo,
                emailSender,
                true,
                ct
            );
        }

        // 2. Process recently expired trials (for Expired + ReEngagement notifications)
        var expiredTrials = await subscriptionRepo.GetExpiredTrialSubscriptionsAsync(
            now.AddDays(-60), // Look back 60 days for re-engagement
            ct
        );

        foreach (var sub in expiredTrials)
        {
            sentCount += await ProcessSubscriptionStagesAsync(
                sub,
                now,
                notificationRepo,
                emailSender,
                false,
                ct
            );
        }

        _logger.LogInformation(
            "TrialNotificationJob: completed. Processed {ActiveCount} active + {ExpiredCount} expired trials, sent {SentCount} notifications.",
            activeTrials.Count,
            expiredTrials.Count,
            sentCount
        );
    }

    private async Task<int> ProcessSubscriptionStagesAsync(
        TenantSubscription sub,
        DateTime now,
        ITrialNotificationRepository notificationRepo,
        IEmailSender emailSender,
        bool isActiveTrialing,
        CancellationToken ct
    )
    {
        var daysSinceStart = (int)(now - sub.StartDate).TotalDays;
        var sentCount = 0;

        foreach (var (stage, triggerDay, requiresActive) in Stages)
        {
            // Skip if we haven't reached this stage yet
            if (daysSinceStart < triggerDay)
                continue;

            // Skip stages that require active trial if the trial is expired
            if (requiresActive && !isActiveTrialing)
                continue;

            // Skip post-expiry stages if the trial is still active
            if (!requiresActive && isActiveTrialing)
                continue;

            // De-duplicate: skip if already sent
            var alreadySent = await notificationRepo.ExistsAsync(sub.Id, stage, ct);
            if (alreadySent)
                continue;

            try
            {
                var templateName = GetEmailTemplate(stage);

                await emailSender.SendTemplatedEmailAsync(
                    sub.TenantId.ToString(), // Resolved by template engine to tenant contact email
                    templateName,
                    new Dictionary<string, string>
                    {
                        ["EditionName"] = sub.Edition?.Name ?? "Trial Plan",
                        ["DaysRemaining"] = Math.Max(
                                0,
                                sub.TrialEndsAt.HasValue
                                    ? (int)(sub.TrialEndsAt.Value - now).TotalDays
                                    : 0
                            )
                            .ToString(),
                        ["TrialEndDate"] = sub.TrialEndsAt?.ToString("MMMM d, yyyy") ?? "N/A",
                        ["Stage"] = stage,
                    },
                    ct
                );

                // Record the notification
                var notification = new TrialNotification
                {
                    Id = Guid.NewGuid(),
                    SubscriptionId = sub.Id,
                    TenantId = sub.TenantId,
                    Stage = stage,
                    SentAt = now,
                    SentToEmail = sub.TenantId.ToString(),
                };
                await notificationRepo.AddAsync(notification, ct);
                sentCount++;

                _logger.LogInformation(
                    "Sent {Stage} notification for Subscription {SubId} (Tenant {TenantId})",
                    stage,
                    sub.Id,
                    sub.TenantId
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to send {Stage} notification for Subscription {SubId}",
                    stage,
                    sub.Id
                );
            }
        }

        return sentCount;
    }

    private static string GetEmailTemplate(string stage) =>
        stage switch
        {
            "Welcome" => "trial_welcome",
            "Midpoint" => "trial_midpoint",
            "3DaysLeft" => "trial_3days_left",
            "LastDay" => "trial_last_day",
            "Expired" => "trial_expired",
            "ReEngagement" => "trial_reengagement",
            _ => "trial_generic",
        };
}
