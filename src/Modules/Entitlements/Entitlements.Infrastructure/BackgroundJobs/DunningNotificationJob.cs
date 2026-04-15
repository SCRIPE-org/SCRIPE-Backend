using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily background job that sends dunning notification emails during the payment
/// failure recovery flow. Scans all PastDue subscriptions and sends stage-appropriate
/// emails based on how far into the grace period the subscription is.
///
/// Stages:
///   "PaymentFailed"     — Sent by webhook handler (not this job) on invoice.payment_failed
///   "GraceWarning"      — Mid-grace: "Your account is at risk, please update payment"
///   "GraceFinalWarning" — Near end: "Last chance — account will be suspended tomorrow"
///   "Expired"           — Sent by SubscriptionReconciliationJob after grace expires
///
/// This job handles the mid-grace warning stages only. The initial failure email
/// is sent by the webhook handler, and the expiry email by the reconciliation job.
///
/// De-duplication: Each notification is tracked in DunningNotification table.
/// Schedule: runs daily at 4:00 AM UTC (after ReconciliationJob at 2:00 AM, TrialNotificationJob at 3:00 AM).
/// </summary>
public sealed class DunningNotificationJob : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DunningNotificationJob> _logger;

    public DunningNotificationJob(
        IServiceProvider serviceProvider,
        ILogger<DunningNotificationJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("DunningNotificationJob started. Waiting for first cycle...");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Calculate delay until next 4:00 AM UTC
                var now = DateTime.UtcNow;
                var next4am = now.Date.AddHours(4);
                if (next4am <= now)
                    next4am = next4am.AddDays(1);

                var delay = next4am - now;
                _logger.LogDebug("DunningNotificationJob: sleeping {Delay} until next run", delay);
                await Task.Delay(delay, stoppingToken);

                await ProcessDunningNotificationsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("DunningNotificationJob stopping (cancellation requested).");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DunningNotificationJob failed. Will retry next cycle.");
                await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
            }
        }
    }

    private async Task ProcessDunningNotificationsAsync(CancellationToken ct)
    {
        _logger.LogInformation("DunningNotificationJob: starting daily dunning scan...");

        using var scope = _serviceProvider.CreateScope();
        var subscriptionRepo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var dunningRepo = scope.ServiceProvider.GetRequiredService<IDunningNotificationRepository>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var tenantRepo = scope.ServiceProvider.GetRequiredService<ITenantRepository>();
        var adminRepo = scope.ServiceProvider.GetRequiredService<IAdminRepository>();
        var urlResolver = scope.ServiceProvider.GetRequiredService<ITenantUrlResolver>();

        var pastDueSubs = await subscriptionRepo.GetPastDueSubscriptionsAsync(ct);
        var now = DateTime.UtcNow;
        var sentCount = 0;

        foreach (var sub in pastDueSubs)
        {
            try
            {
                if (!sub.GracePeriodEndsAt.HasValue)
                    continue;

                var totalGraceDays = sub.Edition?.GracePeriodDays ?? 7;
                var graceStart = sub.GracePeriodEndsAt.Value.AddDays(-totalGraceDays);
                var daysSinceGraceStart = (now - graceStart).TotalDays;
                var daysRemaining = (sub.GracePeriodEndsAt.Value - now).TotalDays;

                // Stage 1: "GraceWarning" — send at ~50% of grace period
                var midpointDay = totalGraceDays / 2.0;
                if (daysSinceGraceStart >= midpointDay && daysRemaining > 2)
                {
                    var alreadySent = await dunningRepo.ExistsAsync(sub.Id, "GraceWarning", ct);
                    if (!alreadySent)
                    {
                        var sent = await SendDunningEmailAsync(
                            sub, "GraceWarning", (int)Math.Ceiling(daysRemaining),
                            tenantRepo, adminRepo, emailSender, urlResolver, dunningRepo, ct);
                        if (sent) sentCount++;
                    }
                }

                // Stage 2: "GraceFinalWarning" — send when <= 2 days remaining
                if (daysRemaining <= 2 && daysRemaining > 0)
                {
                    var alreadySent = await dunningRepo.ExistsAsync(sub.Id, "GraceFinalWarning", ct);
                    if (!alreadySent)
                    {
                        var sent = await SendDunningEmailAsync(
                            sub, "GraceFinalWarning", (int)Math.Ceiling(daysRemaining),
                            tenantRepo, adminRepo, emailSender, urlResolver, dunningRepo, ct);
                        if (sent) sentCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to process dunning notifications for subscription {SubId} (Tenant: {TenantId})",
                    sub.Id, sub.TenantId);
            }
        }

        _logger.LogInformation(
            "DunningNotificationJob: completed. Scanned {Total} PastDue subscriptions, sent {Sent} notifications.",
            pastDueSubs.Count, sentCount);
    }

    private async Task<bool> SendDunningEmailAsync(
        TenantSubscription sub,
        string stage,
        int daysRemaining,
        ITenantRepository tenantRepo,
        IAdminRepository adminRepo,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        IDunningNotificationRepository dunningRepo,
        CancellationToken ct)
    {
        // Resolve tenant + admin email
        var tenant = await tenantRepo.GetByIdAsync(sub.TenantId, ct);
        if (tenant == null) return false;

        var admin = await adminRepo.GetProtectedAdminAsync(sub.TenantId, ct);
        var adminEmail = admin?.Email;
        if (string.IsNullOrWhiteSpace(adminEmail)) return false;

        var adminName = !string.IsNullOrWhiteSpace(admin?.FirstName)
            ? $"{admin.FirstName} {admin.LastName}".Trim()
            : admin?.Username ?? "Admin";

        var editionName = sub.Edition?.DisplayNameEn ?? sub.Edition?.Name ?? "Your Plan";
        var billingUrl = await urlResolver.GetTenantUrlAsync(
            sub.TenantId, tenant.Code, "entitlements/billing-dashboard", ct);

        var (subject, body) = stage switch
        {
            "GraceWarning" => BuildGraceWarningEmail(adminName, tenant.Name, editionName, daysRemaining, billingUrl),
            "GraceFinalWarning" => BuildFinalWarningEmail(adminName, tenant.Name, editionName, daysRemaining, billingUrl),
            _ => (string.Empty, string.Empty)
        };

        if (string.IsNullOrEmpty(subject)) return false;

        await emailSender.SendEmailAsync(adminEmail, subject, body, ct);

        // Record the notification
        await dunningRepo.AddAsync(new DunningNotification
        {
            Id = Guid.NewGuid(),
            SubscriptionId = sub.Id,
            TenantId = sub.TenantId,
            Stage = stage,
            SentAt = DateTime.UtcNow,
            SentToEmail = adminEmail
        }, ct);

        _logger.LogInformation(
            "Sent {Stage} dunning email to {Email} for Subscription {SubId} (Tenant: {TenantName}, {DaysRemaining}d remaining)",
            stage, adminEmail, sub.Id, tenant.Name, daysRemaining);

        return true;
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  Email Templates
    // ────────────────────────────────────────────────────────────────────────────

    private static (string Subject, string Body) BuildGraceWarningEmail(
        string adminName, string tenantName, string editionName, int daysRemaining, string billingUrl)
    {
        var subject = $"⚠️ Action Required — Your {editionName} subscription payment is overdue";
        var body = $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif; background: #0f172a; padding: 0; margin: 0; -webkit-font-smoothing: antialiased;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">

                <!-- Header -->
                <div style="background: linear-gradient(135deg, #f59e0b 0%, #d97706 50%, #b45309 100%); border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
                  <div style="display: inline-block; background: rgba(255,255,255,0.18); border-radius: 50%; width: 64px; height: 64px; line-height: 64px; margin: 0 0 16px; font-size: 28px;">
                    ⚠️
                  </div>
                  <h1 style="color: #ffffff; font-size: 24px; font-weight: 700; margin: 0 0 6px;">Payment Overdue</h1>
                  <p style="color: rgba(255,255,255,0.85); font-size: 14px; margin: 0;">Your subscription requires immediate attention</p>
                </div>

                <!-- Body -->
                <div style="background: #ffffff; padding: 36px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 24px;">
                    Hi <strong>{{adminName}}</strong>,<br/><br/>
                    We were unable to process the payment for your <strong style="color: #d97706;">{{editionName}}</strong> subscription
                    for <strong>{{tenantName}}</strong>. Your account is still active, but you have
                    <strong style="color: #dc2626;">{{daysRemaining}} day(s)</strong> remaining before your access is affected.
                  </p>

                  <!-- Warning Box -->
                  <div style="background: #fffbeb; border: 1px solid #fde68a; border-left: 4px solid #f59e0b; border-radius: 8px; padding: 16px 20px; margin: 0 0 24px;">
                    <p style="color: #92400e; font-size: 14px; margin: 0; font-weight: 500;">
                      🕐 If the payment is not resolved within {{daysRemaining}} day(s), your account features will be
                      downgraded or suspended.
                    </p>
                  </div>

                  <!-- CTA -->
                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{{billingUrl}}" style="display: inline-block; background: linear-gradient(135deg, #f59e0b, #d97706); color: #ffffff; text-decoration: none; padding: 14px 36px; border-radius: 10px; font-size: 15px; font-weight: 600; box-shadow: 0 4px 14px rgba(245, 158, 11, 0.4);">
                      Update Payment Method →
                    </a>
                  </div>

                  <p style="color: #6b7280; font-size: 13px; line-height: 1.6; margin: 0;">
                    If you've already updated your payment method, you can disregard this email.
                    Payment retries happen automatically.
                  </p>
                </div>

                <!-- Footer -->
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 20px 32px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">
                    © {{DateTime.UtcNow.Year}} NEXORA. All rights reserved.
                  </p>
                </div>

              </div>
            </body>
            </html>
            """;
        return (subject, body);
    }

    private static (string Subject, string Body) BuildFinalWarningEmail(
        string adminName, string tenantName, string editionName, int daysRemaining, string billingUrl)
    {
        var subject = $"🚨 URGENT — Your {editionName} subscription will be suspended in {daysRemaining} day(s)";
        var body = $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif; background: #0f172a; padding: 0; margin: 0; -webkit-font-smoothing: antialiased;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">

                <!-- Header -->
                <div style="background: linear-gradient(135deg, #ef4444 0%, #dc2626 50%, #b91c1c 100%); border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
                  <div style="display: inline-block; background: rgba(255,255,255,0.18); border-radius: 50%; width: 64px; height: 64px; line-height: 64px; margin: 0 0 16px; font-size: 28px;">
                    🚨
                  </div>
                  <h1 style="color: #ffffff; font-size: 24px; font-weight: 700; margin: 0 0 6px;">Final Warning</h1>
                  <p style="color: rgba(255,255,255,0.85); font-size: 14px; margin: 0;">Your account will be suspended unless action is taken</p>
                </div>

                <!-- Body -->
                <div style="background: #ffffff; padding: 36px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 24px;">
                    Hi <strong>{{adminName}}</strong>,<br/><br/>
                    This is a <strong style="color: #dc2626;">final notice</strong> regarding the overdue payment for your
                    <strong>{{editionName}}</strong> subscription for <strong>{{tenantName}}</strong>.
                  </p>

                  <!-- Urgent Box -->
                  <div style="background: #fef2f2; border: 1px solid #fecaca; border-left: 4px solid #ef4444; border-radius: 8px; padding: 16px 20px; margin: 0 0 24px;">
                    <p style="color: #991b1b; font-size: 14px; margin: 0; font-weight: 600;">
                      ⏰ Your account will be suspended in {{daysRemaining}} day(s) if payment is not received. You will
                      lose access to all premium features and your data may be affected.
                    </p>
                  </div>

                  <!-- What happens -->
                  <div style="background: #f9fafb; border: 1px solid #e5e7eb; border-radius: 8px; padding: 20px; margin: 0 0 24px;">
                    <h3 style="color: #374151; font-size: 14px; font-weight: 600; margin: 0 0 12px;">What happens if payment fails:</h3>
                    <ul style="color: #6b7280; font-size: 13px; line-height: 2; margin: 0; padding: 0 0 0 20px;">
                      <li>All premium features will be disabled</li>
                      <li>Your team's access will be restricted</li>
                      <li>Your account may be downgraded to a free plan</li>
                    </ul>
                  </div>

                  <!-- CTA -->
                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{{billingUrl}}" style="display: inline-block; background: linear-gradient(135deg, #ef4444, #dc2626); color: #ffffff; text-decoration: none; padding: 16px 40px; border-radius: 10px; font-size: 15px; font-weight: 700; letter-spacing: 0.3px; box-shadow: 0 4px 14px rgba(239, 68, 68, 0.4);">
                      Update Payment Now →
                    </a>
                  </div>

                  <p style="color: #6b7280; font-size: 13px; line-height: 1.6; margin: 0;">
                    Need help? Reply to this email or contact our support team immediately.
                  </p>
                </div>

                <!-- Footer -->
                <div style="background: #f8fafc; border: 1px solid #e5e7eb; border-top: none; border-radius: 0 0 16px 16px; padding: 20px 32px; text-align: center;">
                  <p style="color: #9ca3af; font-size: 12px; margin: 0;">
                    © {{DateTime.UtcNow.Year}} NEXORA. All rights reserved.
                  </p>
                </div>

              </div>
            </body>
            </html>
            """;
        return (subject, body);
    }
}
