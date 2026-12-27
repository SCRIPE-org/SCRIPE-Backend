using AstraFlow.Mediator;
using Core.Application.Events;
using Core.Domain.Events;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily background job that handles the Tier 2 customer account subscription lifecycle:
///
///   1. Trial → Active:   finds CustomerAccountSubscriptions where Status == Trial and TrialEndsAt &lt;= now
///                        → transitions to Active (trial period over, subscription begins)
///
///   2. Active → Expired: finds CustomerAccountSubscriptions where Status == Active and ExpiresAt &lt;= now
///                        and IsAutoRenew == false → transitions to Expired
///
///   3. Auto-Renew:       finds CustomerAccountSubscriptions where Status == Active and ExpiresAt &lt;= now
///                        and IsAutoRenew == true → extends ExpiresAt by one billing cycle
///                        (no payment taken — operator-managed renewals)
///
/// Per-subscription failure isolation: each record is processed in its own try/catch.
/// A failure on one subscription never blocks others.
///
/// Schedule: runs daily at 5:00 AM UTC — after all Tier 1 jobs
///   (Reconciliation@2:00, TrialNotification@3:00, DunningNotification@4:00)
///
/// Provider-agnostic: implements IAutoRegisteredJob, auto-wired by all three providers
/// (Native, Hangfire, Quartz) via BackgroundJobsConfiguration.
/// </summary>
public sealed class CustomerAccountSubscriptionReconciliationJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<CustomerAccountSubscriptionReconciliationJob> _logger;

    public CustomerAccountSubscriptionReconciliationJob(
        IServiceProvider serviceProvider,
        ILogger<CustomerAccountSubscriptionReconciliationJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-customer-account-subscription-reconciliation";
    public string CronExpression => "0 5 * * *"; // 5:00 AM UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{JobId}] Customer account subscription reconciliation job started.", JobId);

        var now = DateTime.UtcNow;
        var trialConverted = 0;
        var expired = 0;
        var autoRenewed = 0;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
            var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();

            // IgnoreQueryFilters on all three steps below: this job runs via
            // _serviceProvider.CreateScope() with no HttpContext, so EntitlementsDbContext's
            // tenant global filter would otherwise only match TenantId == null rows —
            // silently skipping trial conversion/expiry/auto-renew for every real tenant.

            // ── Step 1: Trial → Active ────────────────────────────────────────
            // Subscriptions whose trial period has ended; transition to Active so
            // the subscription proper begins (ExpiresAt was already set to
            // TrialEndsAt + billing cycle duration at creation time).
            var trialExpired = await db.Set<CustomerAccountSubscription>()
                .IgnoreQueryFilters()
                .Where(s =>
                    !s.IsDeleted
                    && s.Status == CustomerAccountSubscriptionStatus.Trial
                    && s.TrialEndsAt.HasValue
                    && s.TrialEndsAt <= now
                )
                .Include(s => s.TenantPlan)
                .ToListAsync(ct);

            foreach (var sub in trialExpired)
            {
                try
                {
                    sub.Status = CustomerAccountSubscriptionStatus.Active;
                    sub.ModifiedAt = now;

                    await publisher.Publish(
                        new DomainEventNotification<CustomerAccountSubscriptionTrialConvertedEvent>(
                            new CustomerAccountSubscriptionTrialConvertedEvent(
                                SubscriptionId: sub.Id,
                                CustomerAccountId: sub.CustomerAccountId,
                                TenantId: sub.TenantId,
                                PlanName: sub.TenantPlan?.Name ?? "Unknown Plan",
                                ConvertedAt: now
                            )
                        ),
                        ct
                    );

                    trialConverted++;
                    _logger.LogInformation(
                        "[{JobId}] CustomerAccountSubscription {SubId} (CustomerAccount: {CustomerAccountId}, Tenant: {TenantId}): Trial → Active",
                        JobId,
                        sub.Id,
                        sub.CustomerAccountId,
                        sub.TenantId
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "[{JobId}] Failed to convert trial for CustomerAccountSubscription {SubId}. Skipping.",
                        JobId,
                        sub.Id
                    );
                }
            }

            // ── Step 2: Active → Expired (non-auto-renew) ────────────────────
            var expiredSubs = await db.Set<CustomerAccountSubscription>()
                .IgnoreQueryFilters()
                .Where(s =>
                    !s.IsDeleted
                    && s.Status == CustomerAccountSubscriptionStatus.Active
                    && s.ExpiresAt.HasValue
                    && s.ExpiresAt <= now
                    && !s.IsAutoRenew
                )
                .Include(s => s.TenantPlan)
                .ToListAsync(ct);

            foreach (var sub in expiredSubs)
            {
                try
                {
                    sub.Status = CustomerAccountSubscriptionStatus.Expired;
                    sub.ModifiedAt = now;

                    await publisher.Publish(
                        new DomainEventNotification<CustomerAccountSubscriptionExpiredEvent>(
                            new CustomerAccountSubscriptionExpiredEvent(
                                SubscriptionId: sub.Id,
                                CustomerAccountId: sub.CustomerAccountId,
                                TenantId: sub.TenantId,
                                PlanName: sub.TenantPlan?.Name ?? "Unknown Plan",
                                ExpiredAt: now
                            )
                        ),
                        ct
                    );

                    expired++;
                    _logger.LogInformation(
                        "[{JobId}] CustomerAccountSubscription {SubId} (CustomerAccount: {CustomerAccountId}, Tenant: {TenantId}): Active → Expired (no auto-renew)",
                        JobId,
                        sub.Id,
                        sub.CustomerAccountId,
                        sub.TenantId
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "[{JobId}] Failed to expire CustomerAccountSubscription {SubId}. Skipping.",
                        JobId,
                        sub.Id
                    );
                }
            }

            // ── Step 3: Auto-Renew (extend ExpiresAt by one billing cycle) ───
            // NOTE: No payment is taken here — auto-renew is user-managed in Tier 2.
            // Automated billing processor integration is handled separately.
            var autoRenewSubs = await db.Set<CustomerAccountSubscription>()
                .IgnoreQueryFilters()
                .Where(s =>
                    !s.IsDeleted
                    && s.Status == CustomerAccountSubscriptionStatus.Active
                    && s.ExpiresAt.HasValue
                    && s.ExpiresAt <= now
                    && s.IsAutoRenew
                    && !s.IsSelfService
                    && (s.PaymentMethod == null || s.PaymentMethod == "manual")
                )
                .Include(s => s.TenantPlan)
                .ToListAsync(ct);

            foreach (var sub in autoRenewSubs)
            {
                try
                {
                    // Extend from current ExpiresAt (not from now) to avoid drift
                    var baseFrom = sub.ExpiresAt!.Value;
                    // Determine renewal cycle from the plan's pricing flags (BillingCycle removed from TenantPlan)
                    var renewPlan = sub.TenantPlan;
                    var cycle =
                        renewPlan != null
                            ? (
                                renewPlan.AllowMonthly ? PlanBillingCycle.Monthly
                                : renewPlan.AllowYearly ? PlanBillingCycle.Yearly
                                : PlanBillingCycle.Monthly
                            )
                            : PlanBillingCycle.Monthly;

                    sub.ExpiresAt = cycle switch
                    {
                        PlanBillingCycle.Yearly => baseFrom.AddYears(1),
                        PlanBillingCycle.Lifetime => null, // Lifetime shouldn't reach here (no ExpiresAt)
                        PlanBillingCycle.Free => null, // Free shouldn't expire either
                        _ => baseFrom.AddMonths(1),
                    };
                    sub.ModifiedAt = now;

                    if (sub.ExpiresAt.HasValue)
                    {
                        await publisher.Publish(
                            new DomainEventNotification<CustomerAccountSubscriptionRenewedEvent>(
                                new CustomerAccountSubscriptionRenewedEvent(
                                    SubscriptionId: sub.Id,
                                    CustomerAccountId: sub.CustomerAccountId,
                                    TenantId: sub.TenantId,
                                    PlanName: sub.TenantPlan?.Name ?? "Unknown Plan",
                                    NewExpiresAt: sub.ExpiresAt.Value,
                                    IsAutoRenew: true
                                )
                            ),
                            ct
                        );
                    }

                    autoRenewed++;
                    _logger.LogInformation(
                        "[{JobId}] CustomerAccountSubscription {SubId} (CustomerAccount: {CustomerAccountId}, Tenant: {TenantId}): auto-renewed until {NewExpiry}",
                        JobId,
                        sub.Id,
                        sub.CustomerAccountId,
                        sub.TenantId,
                        sub.ExpiresAt
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "[{JobId}] Failed to auto-renew CustomerAccountSubscription {SubId}. Skipping.",
                        JobId,
                        sub.Id
                    );
                }
            }

            // ── Batch save (one SaveChanges covers all three passes) ──────────
            var totalChanged = trialConverted + expired + autoRenewed;
            if (totalChanged > 0)
            {
                await db.SaveChangesAsync(ct);
            }

            _logger.LogInformation(
                "[{JobId}] Completed. Trial→Active: {TrialConverted}, Active→Expired: {Expired}, Auto-Renewed: {AutoRenewed}",
                JobId,
                trialConverted,
                expired,
                autoRenewed
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{JobId}] Customer account subscription reconciliation job failed.", JobId);
            throw;
        }
    }
}
