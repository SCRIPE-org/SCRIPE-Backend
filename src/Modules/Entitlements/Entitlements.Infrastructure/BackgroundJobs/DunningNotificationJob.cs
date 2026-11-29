using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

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
///
/// Provider-agnostic: implements IAutoRegisteredJob so it works with Native, Hangfire, and Quartz.
/// </summary>
public sealed class DunningNotificationJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DunningNotificationJob> _logger;

    public DunningNotificationJob(
        IServiceProvider serviceProvider,
        ILogger<DunningNotificationJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-dunning-notification";
    public string CronExpression => "0 4 * * *"; // 4:00 AM UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{JobId}] Starting daily dunning notification scan...", JobId);

        using var scope = _serviceProvider.CreateScope();
        var subscriptionRepo = scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
        var dunningRepo =
            scope.ServiceProvider.GetRequiredService<IDunningNotificationRepository>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var contactResolver = scope.ServiceProvider.GetRequiredService<ITenantAdminEmailResolver>();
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
                            sub,
                            "GraceWarning",
                            (int)Math.Ceiling(daysRemaining),
                            contactResolver,
                            emailSender,
                            urlResolver,
                            dunningRepo,
                            ct
                        );
                        if (sent)
                            sentCount++;
                    }
                }

                // Stage 2: "GraceFinalWarning" — send when <= 2 days remaining
                if (daysRemaining <= 2 && daysRemaining > 0)
                {
                    var alreadySent = await dunningRepo.ExistsAsync(
                        sub.Id,
                        "GraceFinalWarning",
                        ct
                    );
                    if (!alreadySent)
                    {
                        var sent = await SendDunningEmailAsync(
                            sub,
                            "GraceFinalWarning",
                            (int)Math.Ceiling(daysRemaining),
                            contactResolver,
                            emailSender,
                            urlResolver,
                            dunningRepo,
                            ct
                        );
                        if (sent)
                            sentCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to process dunning notifications for subscription {SubId} (Tenant: {TenantId})",
                    sub.Id,
                    sub.TenantId
                );
            }
        }

        _logger.LogInformation(
            "[{JobId}] Completed. Scanned {Total} PastDue subscriptions, sent {Sent} notifications.",
            JobId,
            pastDueSubs.Count,
            sentCount
        );
    }

    private async Task<bool> SendDunningEmailAsync(
        TenantSubscription sub,
        string stage,
        int daysRemaining,
        ITenantAdminEmailResolver contactResolver,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        IDunningNotificationRepository dunningRepo,
        CancellationToken ct
    )
    {
        // Resolve tenant admin contact via Core abstraction
        var contact = await contactResolver.ResolveAsync(sub.TenantId, ct);
        if (contact == null)
            return false;

        var adminEmail = contact.Email;
        var adminName = contact.DisplayName;
        var tenantName = contact.TenantName;

        var editionName = sub.Edition?.DisplayNameEn ?? sub.Edition?.Name ?? "Your Plan";
        var billingUrl = await urlResolver.GetTenantUrlAsync(
            sub.TenantId,
            contact.TenantCode,
            "entitlements/billing-hub",
            ct
        );
        var logoUrl = ScripeEmailTheme.LogoUrl(urlResolver.GetPlatformUrl(""));

        var (subject, body) = stage switch
        {
            "GraceWarning" => BuildGraceWarningEmail(
                adminName,
                tenantName,
                editionName,
                daysRemaining,
                billingUrl,
                logoUrl
            ),
            "GraceFinalWarning" => BuildFinalWarningEmail(
                adminName,
                tenantName,
                editionName,
                daysRemaining,
                billingUrl,
                logoUrl
            ),
            _ => (string.Empty, string.Empty),
        };

        if (string.IsNullOrEmpty(subject))
            return false;

        await emailSender
            .ForRole(EmailSenderRole.Billing)
            .SendEmailAsync(adminEmail, subject, body, ct);

        // Record the notification
        await dunningRepo.AddAsync(
            new DunningNotification
            {
                Id = Guid.NewGuid(),
                SubscriptionId = sub.Id,
                TenantId = sub.TenantId,
                Stage = stage,
                SentAt = DateTime.UtcNow,
                SentToEmail = adminEmail,
            },
            ct
        );

        _logger.LogInformation(
            "Sent {Stage} dunning email for Subscription {SubId} (TenantId: {TenantId}, {DaysRemaining}d remaining)",
            stage,
            sub.Id,
            sub.TenantId,
            daysRemaining
        );

        return true;
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  Email Templates (SCRIPE-branded via ScripeEmailTheme)
    // ────────────────────────────────────────────────────────────────────────────

    private static (string Subject, string Body) BuildGraceWarningEmail(
        string adminName,
        string tenantName,
        string editionName,
        int daysRemaining,
        string billingUrl,
        string? logoUrl
    )
    {
        var subject = $"⚠️ Action Required — Your {editionName} subscription payment is overdue";
        var content =
            P($"Hi {Strong(adminName)},")
            + P(
                $"We were unable to process the payment for your {Em(editionName)} subscription for {Strong(tenantName)}. Your account is still fully active, but you have {Strong($"{daysRemaining} day(s)")} remaining to resolve the payment."
            )
            + Callout(
                $"🕐 If the payment is not resolved within <strong>{daysRemaining} day(s)</strong>, your account features will be downgraded or suspended.",
                EmailTone.Warning
            )
            + Button(billingUrl, "Update Payment Method →", EmailTone.Warning)
            + Muted(
                "Already updated your payment method? You can disregard this email — payment retries happen automatically."
            );

        var body = Page(
            "Payment overdue",
            "Your subscription needs attention",
            content,
            logoUrl,
            preheader: $"{daysRemaining} day(s) left to update your payment method."
        );
        return (subject, body);
    }

    private static (string Subject, string Body) BuildFinalWarningEmail(
        string adminName,
        string tenantName,
        string editionName,
        int daysRemaining,
        string billingUrl,
        string? logoUrl
    )
    {
        var subject =
            $"🚨 URGENT — Your {editionName} subscription will be suspended in {daysRemaining} day(s)";
        var content =
            P($"Hi {Strong(adminName)},")
            + P(
                $"This is a {Strong("final notice")} regarding the overdue payment for your {Em(editionName)} subscription for {Strong(tenantName)}."
            )
            + Callout(
                $"⏰ Your account will be suspended in <strong>{daysRemaining} day(s)</strong> if payment is not received. You will lose access to all premium features.",
                EmailTone.Danger
            )
            + Card(
                $"<ul style=\"margin:0;padding:0 0 0 20px;font-family:{FontStack};font-size:13px;line-height:2;color:{TextBody};\">"
                    + "<li>All premium features will be disabled</li>"
                    + "<li>Your team's access will be restricted</li>"
                    + "<li>Your account may be downgraded to a free plan</li>"
                    + "</ul>",
                "What happens if payment fails"
            )
            + Button(billingUrl, "Update Payment Now →", EmailTone.Danger)
            + Muted("Need help? Reply to this email or contact our support team immediately.");

        var body = Page(
            "Final warning 🚨",
            "Your account will be suspended unless action is taken",
            content,
            logoUrl,
            preheader: $"Suspension in {daysRemaining} day(s) — update your payment now."
        );
        return (subject, body);
    }
}
