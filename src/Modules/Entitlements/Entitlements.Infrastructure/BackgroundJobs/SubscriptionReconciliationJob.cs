using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily background job that handles subscription lifecycle:
///
///   1. Finds subscriptions with Status == Trialing and TrialEndsAt &lt; now
///   2. If GracePeriodEndsAt is set and &gt; now → transitions to GracePeriod (keeps active)
///   3. If GracePeriodEndsAt &lt;= now or not set → checks ExpiryBehavior:
///      a. Fallback: if edition has a fallback → cancel current, create Lifetime sub on fallback edition
///      b. Suspend (or no fallback): expire and publish SubscriptionExpiredEvent
///   4. Invalidates feature cache for affected tenants
///
/// Schedule: runs daily at 2:00 AM UTC
/// </summary>
public sealed class SubscriptionReconciliationJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SubscriptionReconciliationJob> _logger;

    public SubscriptionReconciliationJob(
        IServiceProvider serviceProvider,
        ILogger<SubscriptionReconciliationJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-subscription-reconciliation";
    public string CronExpression => "0 2 * * *"; // 2:00 AM daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Subscription reconciliation job started");

        var now = DateTime.UtcNow;
        var expired = 0;
        var graceStarted = 0;
        var downgraded = 0;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var subscriptionRepo =
                scope.ServiceProvider.GetRequiredService<ISubscriptionRepository>();
            var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
            var featureCache = scope.ServiceProvider.GetRequiredService<IFeatureCache>();
            var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
            var featureChecker = scope.ServiceProvider.GetRequiredService<IFeatureChecker>();
            var resourceCountProvider =
                scope.ServiceProvider.GetService<ITenantResourceCountProvider>();
            var quotaProvisioner =
                scope.ServiceProvider.GetRequiredService<IQuotaCounterProvisioner>();
            var hierarchyService =
                scope.ServiceProvider.GetRequiredService<ITenantHierarchyService>();
            var overrideRepo =
                scope.ServiceProvider.GetRequiredService<IFeatureOverrideRepository>();
            var pricingService =
                scope.ServiceProvider.GetRequiredService<ISubscriptionPricingService>();
            var dbContext =
                scope.ServiceProvider.GetRequiredService<Persistence.EntitlementsDbContext>();
            var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
            var adminRepo = scope.ServiceProvider.GetRequiredService<IAdminRepository>();
            var tenantRepo = scope.ServiceProvider.GetRequiredService<ITenantRepository>();
            var urlResolver = scope.ServiceProvider.GetRequiredService<ITenantUrlResolver>();
            var dunningRepo = scope.ServiceProvider.GetRequiredService<IDunningNotificationRepository>();

            // Find all trialing subscriptions that have passed their trial end date
            var trialingSubscriptions = await subscriptionRepo.GetExpiredSubscriptionsAsync(
                now,
                ct
            );

            foreach (var sub in trialingSubscriptions)
            {
                try
                {
                    if (sub.GracePeriodEndsAt.HasValue && sub.GracePeriodEndsAt.Value > now)
                    {
                        // Trial ended but grace period still active — mark as grace period
                        graceStarted++;
                        _logger.LogDebug(
                            "Subscription {SubId} for tenant {TenantId}: trial ended, grace period until {GraceEnd}",
                            sub.Id,
                            sub.TenantId,
                            sub.GracePeriodEndsAt
                        );
                    }
                    else
                    {
                        // Trial and grace period both expired → try fallback or expire
                        var wasDowngraded = await TryFallbackOrExpireAsync(
                            sub,
                            now,
                            subscriptionRepo,
                            editionRepo,
                            featureCache,
                            publisher,
                            featureChecker,
                            resourceCountProvider,
                            quotaProvisioner,
                            hierarchyService,
                            overrideRepo,
                            pricingService,
                            dbContext,
                            emailSender,
                            adminRepo,
                            tenantRepo,
                            urlResolver,
                            dunningRepo,
                            ct
                        );

                        if (wasDowngraded)
                            downgraded++;
                        else
                            expired++;
                    }
                }
                catch (Exception ex)
                {
                    // ARCH-03: Per-subscription isolation — log and continue to next
                    _logger.LogError(ex,
                        "Reconciliation failed for subscription {SubId} (Tenant: {TenantId}). Skipping.",
                        sub.Id, sub.TenantId);
                }
            }

            // Also check for expired grace periods on subscriptions still active
            var graceExpired = await subscriptionRepo.GetExpiredGracePeriodsAsync(now, ct);
            foreach (var sub in graceExpired)
            {
                try
                {
                    var wasDowngraded = await TryFallbackOrExpireAsync(
                        sub,
                        now,
                        subscriptionRepo,
                        editionRepo,
                        featureCache,
                        publisher,
                        featureChecker,
                        resourceCountProvider,
                        quotaProvisioner,
                        hierarchyService,
                        overrideRepo,
                        pricingService,
                        dbContext,
                        emailSender,
                        adminRepo,
                        tenantRepo,
                        urlResolver,
                        dunningRepo,
                        ct
                    );

                    if (wasDowngraded)
                        downgraded++;
                    else
                        expired++;
                }
                catch (Exception ex)
                {
                    // ARCH-03: Per-subscription isolation — log and continue to next
                    _logger.LogError(ex,
                        "Reconciliation failed for grace-expired subscription {SubId} (Tenant: {TenantId}). Skipping.",
                        sub.Id, sub.TenantId);
                }
            }

            // Save all changes
            if (expired > 0 || graceStarted > 0 || downgraded > 0)
            {
                await dbContext.SaveChangesAsync(ct);
            }

            _logger.LogInformation(
                "Subscription reconciliation completed: {Expired} expired, {Downgraded} downgraded to fallback, {GraceStarted} in grace period",
                expired,
                downgraded,
                graceStarted
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Subscription reconciliation job failed");
            throw;
        }
    }

    /// <summary>
    /// Checks ExpiryBehavior and either downgrades to fallback edition or expires the subscription.
    /// Returns true if fallback downgrade was performed, false if expired normally.
    /// </summary>
    private async Task<bool> TryFallbackOrExpireAsync(
        TenantSubscription sub,
        DateTime now,
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IFeatureCache featureCache,
        IPublisher publisher,
        IFeatureChecker featureChecker,
        ITenantResourceCountProvider? resourceCountProvider,
        IQuotaCounterProvisioner quotaProvisioner,
        ITenantHierarchyService hierarchyService,
        IFeatureOverrideRepository overrideRepo,
        ISubscriptionPricingService pricingService,
        Persistence.EntitlementsDbContext dbContext,
        IEmailSender emailSender,
        IAdminRepository adminRepo,
        ITenantRepository tenantRepo,
        ITenantUrlResolver urlResolver,
        IDunningNotificationRepository dunningRepo,
        CancellationToken ct
    )
    {
        // Check if fallback downgrade should happen
        if (sub.ExpiryBehavior == ExpiryBehavior.Fallback && sub.Edition?.FallbackEditionId != null)
        {
            var fallbackEdition = await editionRepo.GetByIdAsync(
                sub.Edition.FallbackEditionId.Value,
                ct
            );

            if (fallbackEdition != null && !fallbackEdition.IsDeleted && !fallbackEdition.IsRetired)
            {
                // Cancel current subscription
                // A6: Save original EndDate BEFORE mutation for downgrade tracking
                var originalEndDate = sub.EndDate;
                sub.Status = SubscriptionStatus.Expired;
                sub.IsActive = false; // G2: mark inactive on expiry
                sub.EndDate = now;

                // Soft-delete overrides — they belong to the old edition
                await overrideRepo.SoftDeleteByTenantAsync(sub.TenantId, ct);

                // ── IMPORTANT: Flush soft-delete to DB so pricing query sees updated state ──
                await dbContext.SaveChangesAsync(ct);

                // Calculate pricing for fallback edition
                var fallbackPricing = await pricingService.CalculateAsync(
                    fallbackEdition.Id,
                    sub.Currency,
                    SubscriptionType.Lifetime,
                    sub.TenantId,
                    ct
                );

                // Create new Lifetime subscription on fallback edition
                var fallbackSub = new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = sub.TenantId,
                    EditionId = fallbackEdition.Id,
                    Type = SubscriptionType.Lifetime,
                    Status = SubscriptionStatus.Active,
                    StartDate = now,
                    EndDate = null,
                    ExpiryBehavior = ExpiryBehavior.Suspend, // Fallback plan itself suspends on expiry
                    IsActive = true,
                    // Downgrade tracking (?? preserves original plan through cascading downgrades)
                    DowngradedFromEditionId = sub.DowngradedFromEditionId ?? sub.EditionId,
                    DowngradedFromType = sub.DowngradedFromType ?? sub.Type,
                    DowngradedFromEndDate = sub.DowngradedFromEndDate ?? originalEndDate, // A6: use original, not mutated
                    DowngradedAt = sub.DowngradedAt ?? now,
                    // Pricing for fallback edition
                    Currency = fallbackPricing.Currency,
                    BaseAmount = fallbackPricing.BaseAmount,
                    AdjustmentAmount = fallbackPricing.AdjustmentAmount,
                    TotalAmount = fallbackPricing.TotalAmount,
                    TotalAmountUsd = fallbackPricing.TotalAmountUsd,
                    ExchangeRateToUsd = fallbackPricing.ExchangeRateToUsd,
                    // ── CARRY PROMOTION from old sub so Restore can recover it ──
                    AppliedPromotionId = sub.AppliedPromotionId,
                    AppliedPromoCode = sub.AppliedPromoCode,
                    AppliedPromotionName = sub.AppliedPromotionName,
                    PromotionDiscount = sub.PromotionDiscount,
                };

                await subscriptionRepo.AddAsync(fallbackSub, ct);

                // Invalidate and re-sync with new edition features
                featureCache.InvalidateTenant(sub.TenantId);

                // Publish SubscriptionChangedEvent (NOT SubscriptionExpiredEvent)
                // so Identity module re-syncs permissions but does NOT deactivate the tenant
                var fallbackWithFeatures = await editionRepo.GetWithFeaturesAsync(
                    fallbackEdition.Id,
                    ct
                );
                var features = new Dictionary<string, string>();
                if (fallbackWithFeatures?.Features != null)
                {
                    foreach (var ef in fallbackWithFeatures.Features)
                    {
                        if (!string.IsNullOrEmpty(ef.Feature?.Name))
                            features[ef.Feature.Name] = ef.Value;
                    }
                }

                await publisher.Publish(
                    new DomainEventNotification<SubscriptionChangedEvent>(
                        new SubscriptionChangedEvent(
                            TenantId: sub.TenantId,
                            EditionId: fallbackEdition.Id,
                            EditionName: fallbackEdition.Name,
                            EndDate: null,
                            EffectiveFeatures: features
                        )
                    ),
                    ct
                );

                // Provision QuotaCounter rows for the new fallback edition
                var parentTenantId = await hierarchyService.GetParentTenantIdAsync(
                    sub.TenantId,
                    ct
                );
                await quotaProvisioner.ProvisionAsync(sub.TenantId, features, parentTenantId, ct);

                _logger.LogInformation(
                    "Subscription {SubId} for tenant {TenantId}: downgraded to fallback edition '{FallbackEdition}'",
                    sub.Id,
                    sub.TenantId,
                    fallbackEdition.Name
                );

                // ── OVERFLOW DETECTION ──
                // Compare current resource counts against the new edition's limits
                if (resourceCountProvider != null)
                {
                    await DetectAndPublishOverflowAsync(
                        sub.TenantId,
                        fallbackEdition,
                        featureChecker,
                        resourceCountProvider,
                        publisher,
                        ct
                    );
                }

                // ── Dunning Stage 4: Send "Account Downgraded" email ──
                await SendExpiredDunningEmailAsync(
                    sub, fallbackEdition.DisplayNameEn ?? fallbackEdition.Name,
                    emailSender, adminRepo, tenantRepo, urlResolver, dunningRepo, ct);

                return true;
            }
        }

        // No fallback available or ExpiryBehavior == Suspend → expire normally
        sub.Status = SubscriptionStatus.Expired;
        sub.IsActive = false; // G2: mark inactive on expiry
        sub.EndDate = now;

        // Soft-delete overrides to prevent stale data leaking into future subscriptions
        await overrideRepo.SoftDeleteByTenantAsync(sub.TenantId, ct);

        featureCache.InvalidateTenant(sub.TenantId);

        await publisher.Publish(
            new DomainEventNotification<SubscriptionExpiredEvent>(
                new SubscriptionExpiredEvent(
                    TenantId: sub.TenantId,
                    EditionId: sub.EditionId,
                    EditionName: sub.Edition?.Name,
                    ExpiredAt: now
                )
            ),
            ct
        );

        _logger.LogInformation(
            "Subscription {SubId} for tenant {TenantId}: expired (trial/subscription + grace ended)",
            sub.Id,
            sub.TenantId
        );

        // ── Dunning Stage 4: Send "Account Expired" email ──
        await SendExpiredDunningEmailAsync(
            sub, null,
            emailSender, adminRepo, tenantRepo, urlResolver, dunningRepo, ct);

        return false;
    }

    /// <summary>
    /// After a downgrade, checks if the tenant's current resource counts exceed the
    /// new (fallback) edition's limits. If overflow is detected, publishes OverflowDetectedEvent.
    /// Resources beyond the limit are NOT deleted — they are "grandfathered" but the tenant
    /// cannot create NEW resources until they're under the limit (enforced by quota checks).
    /// </summary>
    private async Task DetectAndPublishOverflowAsync(
        Guid tenantId,
        Edition newEdition,
        IFeatureChecker featureChecker,
        ITenantResourceCountProvider resourceCountProvider,
        IPublisher publisher,
        CancellationToken ct
    )
    {
        var overflows = new List<OverflowItem>();

        // Feature-to-count mapping
        var checks = new (string FeatureCode, Func<Task<int>> GetCount)[]
        {
            (
                "Identity.Admins.MaxPerTenant",
                () => resourceCountProvider.GetAdminCountAsync(tenantId, ct)
            ),
            (
                "Identity.Roles.MaxPerTenant",
                () => resourceCountProvider.GetRoleCountAsync(tenantId, ct)
            ),
            (
                "Identity.SubTenants.MaxPerTenant",
                () => resourceCountProvider.GetSubTenantCountAsync(tenantId, ct)
            ),
            (
                "Identity.UserGroups.MaxPerTenant",
                () => resourceCountProvider.GetUserGroupCountAsync(tenantId, ct)
            ),
        };

        foreach (var (featureCode, getCount) in checks)
        {
            var limit = await featureChecker.GetLimitAsync(tenantId, featureCode, ct);

            if (limit == -1)
                continue; // Unlimited — no overflow possible

            var currentCount = await getCount();
            if (currentCount > limit)
            {
                overflows.Add(
                    new OverflowItem(
                        FeatureCode: featureCode,
                        Limit: limit,
                        CurrentCount: currentCount,
                        OverflowAmount: currentCount - limit
                    )
                );
            }
        }

        if (overflows.Count > 0)
        {
            _logger.LogWarning(
                "Tenant {TenantId} has {OverflowCount} resource overflows after downgrade to '{EditionName}': {Overflows}",
                tenantId,
                overflows.Count,
                newEdition.Name,
                string.Join(
                    ", ",
                    overflows.Select(o =>
                        $"{o.FeatureCode}: {o.CurrentCount}/{o.Limit} (+{o.OverflowAmount})"
                    )
                )
            );

            await publisher.Publish(
                new DomainEventNotification<OverflowDetectedEvent>(
                    new OverflowDetectedEvent(
                        TenantId: tenantId,
                        NewEditionId: newEdition.Id,
                        NewEditionName: newEdition.Name,
                        Overflows: overflows
                    )
                ),
                ct
            );
        }
    }

    // ────────────────────────────────────────────────────────────────────────────
    //  Dunning Stage 4: Expired / Downgraded Email
    // ────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Sends the final dunning email after grace period expiry.
    /// If fallbackEditionName is provided → "Account Downgraded" email.
    /// If null → "Account Expired/Suspended" email.
    /// </summary>
    private async Task SendExpiredDunningEmailAsync(
        TenantSubscription sub,
        string? fallbackEditionName,
        IEmailSender emailSender,
        IAdminRepository adminRepo,
        ITenantRepository tenantRepo,
        ITenantUrlResolver urlResolver,
        IDunningNotificationRepository dunningRepo,
        CancellationToken ct)
    {
        try
        {
            // Dedup: check if we already sent this stage for this subscription
            var alreadySent = await dunningRepo.ExistsAsync(sub.Id, "Expired", ct);
            if (alreadySent) return;

            var tenant = await tenantRepo.GetByIdAsync(sub.TenantId, ct);
            if (tenant == null) return;

            var admin = await adminRepo.GetProtectedAdminAsync(sub.TenantId, ct);
            if (admin == null || string.IsNullOrWhiteSpace(admin.Email)) return;

            var adminName = !string.IsNullOrWhiteSpace(admin.FirstName)
                ? $"{admin.FirstName} {admin.LastName}".Trim()
                : admin.Username ?? "Admin";

            var editionName = sub.Edition?.DisplayNameEn ?? sub.Edition?.Name ?? "Your Plan";
            var billingUrl = await urlResolver.GetTenantUrlAsync(
                sub.TenantId, tenant.Code, "entitlements/billing-dashboard", ct);

            var isDowngrade = !string.IsNullOrEmpty(fallbackEditionName);
            var subject = isDowngrade
                ? $"📦 Your {editionName} subscription has been downgraded to {fallbackEditionName}"
                : $"⛔ Your {editionName} subscription has been suspended";

            var body = BuildExpiredEmailBody(adminName, tenant.Name, editionName, fallbackEditionName, billingUrl);

            await emailSender.SendEmailAsync(admin.Email, subject, body, ct);

            // Track notification
            await dunningRepo.AddAsync(new DunningNotification
            {
                Id = Guid.NewGuid(),
                SubscriptionId = sub.Id,
                TenantId = sub.TenantId,
                Stage = "Expired",
                SentAt = DateTime.UtcNow,
                SentToEmail = admin.Email
            }, ct);

            _logger.LogInformation(
                "Sent Expired dunning email to {Email} for Subscription {SubId} (Tenant: {TenantName}, Downgraded: {IsDowngrade})",
                admin.Email, sub.Id, tenant.Name, isDowngrade);
        }
        catch (Exception ex)
        {
            // Email failure must NOT break the reconciliation job
            _logger.LogWarning(ex,
                "Failed to send expired dunning email for Subscription {SubId}",
                sub.Id);
        }
    }

    private static string BuildExpiredEmailBody(
        string adminName, string tenantName, string editionName,
        string? fallbackEditionName, string billingUrl)
    {
        var isDowngrade = !string.IsNullOrEmpty(fallbackEditionName);
        var headerGradient = isDowngrade
            ? "linear-gradient(135deg, #8b5cf6 0%, #7c3aed 50%, #6d28d9 100%)"
            : "linear-gradient(135deg, #ef4444 0%, #dc2626 50%, #b91c1c 100%)";
        var headerIcon = isDowngrade ? "📦" : "⛔";
        var headerTitle = isDowngrade ? "Plan Downgraded" : "Account Suspended";
        var headerSubtext = isDowngrade
            ? $"Your plan has been changed to {fallbackEditionName}"
            : "Your subscription has been suspended due to non-payment";

        var actionSection = isDowngrade
            ? $$"""
                  <div style="background: #f5f3ff; border: 1px solid #ddd6fe; border-left: 4px solid #8b5cf6; border-radius: 8px; padding: 16px 20px; margin: 0 0 24px;">
                    <p style="color: #5b21b6; font-size: 14px; margin: 0; font-weight: 500;">
                      Your account has been moved to the <strong>{{fallbackEditionName}}</strong> plan. Some premium features
                      may no longer be available. You can upgrade at any time to restore full access.
                    </p>
                  </div>
              """
            : $$"""
                  <div style="background: #fef2f2; border: 1px solid #fecaca; border-left: 4px solid #ef4444; border-radius: 8px; padding: 16px 20px; margin: 0 0 24px;">
                    <p style="color: #991b1b; font-size: 14px; margin: 0; font-weight: 600;">
                      Your account access has been suspended. Your data is safe, but you will not be able to use
                      premium features until payment is resolved.
                    </p>
                  </div>
              """;

        var ctaColor = isDowngrade
            ? "linear-gradient(135deg, #8b5cf6, #7c3aed)"
            : "linear-gradient(135deg, #ef4444, #dc2626)";
        var ctaText = isDowngrade ? "Upgrade Your Plan →" : "Reactivate Account →";

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1.0"></head>
            <body style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif; background: #0f172a; padding: 0; margin: 0; -webkit-font-smoothing: antialiased;">
              <div style="max-width: 600px; margin: 0 auto; padding: 40px 20px;">

                <!-- Header -->
                <div style="background: {{headerGradient}}; border-radius: 16px 16px 0 0; padding: 40px 32px; text-align: center;">
                  <div style="display: inline-block; background: rgba(255,255,255,0.18); border-radius: 50%; width: 64px; height: 64px; line-height: 64px; margin: 0 0 16px; font-size: 28px;">
                    {{headerIcon}}
                  </div>
                  <h1 style="color: #ffffff; font-size: 24px; font-weight: 700; margin: 0 0 6px;">{{headerTitle}}</h1>
                  <p style="color: rgba(255,255,255,0.85); font-size: 14px; margin: 0;">{{headerSubtext}}</p>
                </div>

                <!-- Body -->
                <div style="background: #ffffff; padding: 36px 32px; border-left: 1px solid #e5e7eb; border-right: 1px solid #e5e7eb;">
                  <p style="color: #374151; font-size: 15px; line-height: 1.7; margin: 0 0 24px;">
                    Hi <strong>{{adminName}}</strong>,<br/><br/>
                    The grace period for your <strong>{{editionName}}</strong> subscription
                    for <strong>{{tenantName}}</strong> has ended.
                  </p>

                  {{actionSection}}

                  <!-- CTA -->
                  <div style="text-align: center; margin: 0 0 24px;">
                    <a href="{{billingUrl}}" style="display: inline-block; background: {{ctaColor}}; color: #ffffff; text-decoration: none; padding: 14px 36px; border-radius: 10px; font-size: 15px; font-weight: 600; box-shadow: 0 4px 14px rgba(0,0,0,0.2);">
                      {{ctaText}}
                    </a>
                  </div>

                  <p style="color: #6b7280; font-size: 13px; line-height: 1.6; margin: 0;">
                    Need help? Reply to this email or contact our support team.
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
    }
}
