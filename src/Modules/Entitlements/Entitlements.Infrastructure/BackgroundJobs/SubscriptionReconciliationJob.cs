// FILE-EXCEPTION: file length

using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;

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
            var contactResolver =
                scope.ServiceProvider.GetRequiredService<ITenantUserEmailResolver>();
            var urlResolver = scope.ServiceProvider.GetRequiredService<ITenantUrlResolver>();
            var dunningRepo =
                scope.ServiceProvider.GetRequiredService<IDunningNotificationRepository>();
            var tenantInfoResolver = scope.ServiceProvider.GetService<ITenantInfoResolver>();
            var featureRepo = scope.ServiceProvider.GetService<IFeatureRepository>();

            var internalTenantIds = new HashSet<Guid>();
            if (tenantInfoResolver is not null)
            {
                foreach (var internalId in await tenantInfoResolver.GetInternalTenantIdsAsync(ct))
                    internalTenantIds.Add(internalId);
            }

            var internalEditionIds = await dbContext
                .Editions.IgnoreQueryFilters()
                .Where(e => e.Scope == EditionScope.Internal)
                .Select(e => e.Id)
                .ToListAsync(ct);
            if (internalEditionIds.Count > 0)
            {
                var dbInternalTenantIds = await dbContext
                    .TenantSubscriptions.IgnoreQueryFilters()
                    .Where(s => internalEditionIds.Contains(s.EditionId))
                    .Select(s => s.TenantId)
                    .ToListAsync(ct);
                foreach (var internalId in dbInternalTenantIds)
                    internalTenantIds.Add(internalId);
            }

            // Find all trialing subscriptions that have passed their trial end date
            var trialingSubscriptions = await subscriptionRepo.GetExpiredSubscriptionsAsync(
                now,
                ct
            );

            var batch = new ExpiryBatch(dbContext, featureCache);
            var reconciledIds = new HashSet<Guid>();
            foreach (var sub in trialingSubscriptions)
            {
                if (
                    internalTenantIds.Contains(sub.TenantId)
                    || sub.Edition?.Scope == EditionScope.Internal
                )
                    continue;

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
                            featureRepo,
                            pricingService,
                            batch,
                            emailSender,
                            contactResolver,
                            urlResolver,
                            dunningRepo,
                            ct
                        );

                        reconciledIds.Add(sub.Id);
                        if (wasDowngraded)
                            downgraded++;
                        else
                            expired++;
                    }
                }
                catch (Exception ex)
                {
                    // ARCH-03: Per-subscription isolation — log and continue to next
                    _logger.LogError(
                        ex,
                        "Reconciliation failed for subscription {SubId} (Tenant: {TenantId}). Skipping.",
                        sub.Id,
                        sub.TenantId
                    );
                }
            }

            // Also check for expired grace periods on subscriptions still active
            var graceExpired = await subscriptionRepo.GetExpiredGracePeriodsAsync(now, ct);
            foreach (var sub in graceExpired)
            {
                // The grace query runs before SaveChanges and may return the same row.
                // Skip only transitions completed in the first pass of this run.
                if (reconciledIds.Contains(sub.Id))
                    continue;

                if (
                    internalTenantIds.Contains(sub.TenantId)
                    || sub.Edition?.Scope == EditionScope.Internal
                )
                    continue;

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
                        featureRepo,
                        pricingService,
                        batch,
                        emailSender,
                        contactResolver,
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
                    _logger.LogError(
                        ex,
                        "Reconciliation failed for grace-expired subscription {SubId} (Tenant: {TenantId}). Skipping.",
                        sub.Id,
                        sub.TenantId
                    );
                }
            }

            // Save all changes
            if (expired > 0 || graceStarted > 0 || downgraded > 0)
            {
                await batch.SaveChangesAsync(ct);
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

    // A fallback save can flush expirations staged by earlier rows in this same job.
    private sealed class ExpiryBatch(
        Persistence.EntitlementsDbContext dbContext,
        IFeatureCache featureCache
    )
    {
        private readonly HashSet<Guid> _pendingTenants = [];

        public void Expire(TenantSubscription subscription, DateTime now)
        {
            subscription.Status = SubscriptionStatus.Expired;
            subscription.IsActive = false;
            subscription.EndDate = now;
            _pendingTenants.Add(subscription.TenantId);
        }

        public async Task SaveChangesAsync(CancellationToken ct)
        {
            await dbContext.SaveChangesAsync(ct);

            // Readers may have reloaded the old grant before the write became visible.
            // Advance the tenant version so a late load cannot put that grant back.
            foreach (var tenantId in _pendingTenants)
                featureCache.InvalidateTenant(tenantId);
            _pendingTenants.Clear();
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
        IFeatureRepository? featureRepo,
        ISubscriptionPricingService pricingService,
        ExpiryBatch batch,
        IEmailSender emailSender,
        ITenantUserEmailResolver contactResolver,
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
                batch.Expire(sub, now);

                // Soft-delete overrides — they belong to the old edition
                await overrideRepo.SoftDeleteByTenantAsync(sub.TenantId, ct);

                // ── IMPORTANT: Flush soft-delete to DB so pricing query sees updated state ──
                await batch.SaveChangesAsync(ct);

                var resolvedType = fallbackEdition.IsFree
                    ? SubscriptionType.Free
                    : SubscriptionType.Lifetime;

                // Calculate pricing for fallback edition
                var fallbackPricing = await pricingService.CalculateAsync(
                    fallbackEdition.Id,
                    sub.Currency,
                    resolvedType,
                    sub.TenantId,
                    ct
                );

                // Create new Lifetime/Free subscription on fallback edition
                var fallbackSub = new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = sub.TenantId,
                    EditionId = fallbackEdition.Id,
                    Type = resolvedType,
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

                // Flush expired sub mutation and inserted fallbackSub before sync & overflow checks
                await batch.SaveChangesAsync(ct);

                // Invalidate and re-sync with unified fallback effective features (packs + defaults + overrides)
                await EffectiveFeatureMapBuilder.PublishTenantFeatureSyncAsync(
                    sub.TenantId,
                    subscriptionRepo,
                    editionRepo,
                    overrideRepo,
                    featureRepo,
                    featureCache,
                    publisher,
                    fallbackSubscription: fallbackSub,
                    ct: ct
                );

                // VEN-01B: quota provisioning removed here. The SubscriptionChangedEvent published
                // above is handled by SubscriptionQuotaProvisioningHandler, which provisions the
                // fallback edition's limits — the downgrade path is no longer special-cased.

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
                    sub,
                    fallbackEdition.DisplayNameEn ?? fallbackEdition.Name,
                    emailSender,
                    contactResolver,
                    urlResolver,
                    dunningRepo,
                    ct
                );

                return true;
            }
        }

        // No fallback available or ExpiryBehavior == Suspend → expire normally
        batch.Expire(sub, now);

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
            sub,
            null,
            emailSender,
            contactResolver,
            urlResolver,
            dunningRepo,
            ct
        );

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
                "Identity.Users.MaxPerTenant",
                () => resourceCountProvider.GetUserCountAsync(tenantId, ct)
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
        ITenantUserEmailResolver contactResolver,
        ITenantUrlResolver urlResolver,
        IDunningNotificationRepository dunningRepo,
        CancellationToken ct
    )
    {
        try
        {
            // Dedup: check if we already sent this stage for this subscription
            var alreadySent = await dunningRepo.ExistsAsync(sub.Id, "Expired", ct);
            if (alreadySent)
                return;

            var contact = await contactResolver.ResolveAsync(sub.TenantId, ct);
            if (contact == null)
                return;

            var editionName = sub.Edition?.DisplayNameEn ?? sub.Edition?.Name ?? "Your Plan";
            var billingUrl = await urlResolver.GetTenantUrlAsync(
                sub.TenantId,
                contact.TenantCode,
                "entitlements/billing-hub",
                ct
            );

            var isDowngrade = !string.IsNullOrEmpty(fallbackEditionName);
            var subject = isDowngrade
                ? $"📦 Your {editionName} subscription has been downgraded to {fallbackEditionName}"
                : $"⛔ Your {editionName} subscription has been suspended";

            var logoUrl = ScripeEmailTheme.LogoUrl(urlResolver.GetPlatformUrl(""));
            var body = BuildExpiredEmailBody(
                contact.DisplayName,
                contact.TenantName,
                editionName,
                fallbackEditionName,
                billingUrl,
                logoUrl
            );

            await emailSender
                .ForRole(EmailSenderRole.Billing)
                .SendEmailAsync(contact.Email, subject, body, ct);

            // Track notification
            await dunningRepo.AddAsync(
                new DunningNotification
                {
                    Id = Guid.NewGuid(),
                    SubscriptionId = sub.Id,
                    TenantId = sub.TenantId,
                    Stage = "Expired",
                    SentAt = DateTime.UtcNow,
                    SentToEmail = contact.Email,
                },
                ct
            );

            _logger.LogInformation(
                "Sent expired dunning email for Subscription {SubId} (TenantId: {TenantId}, Downgraded: {IsDowngrade})",
                sub.Id,
                sub.TenantId,
                isDowngrade
            );
        }
        catch (Exception ex)
        {
            // Email failure must NOT break the reconciliation job
            _logger.LogWarning(
                ex,
                "Failed to send expired dunning email for Subscription {SubId}",
                sub.Id
            );
        }
    }

    private static string BuildExpiredEmailBody(
        string userName,
        string tenantName,
        string editionName,
        string? fallbackEditionName,
        string billingUrl,
        string? logoUrl
    )
    {
        var isDowngrade = !string.IsNullOrEmpty(fallbackEditionName);
        var headerTitle = isDowngrade ? "Plan downgraded 📦" : "Account suspended ⛔";
        var headerSubtext = isDowngrade
            ? $"Your plan has been changed to {fallbackEditionName}"
            : "Your subscription has been suspended due to non-payment";
        var tone = isDowngrade ? EmailTone.Brand : EmailTone.Danger;

        var actionSection = isDowngrade
            ? Callout(
                $"Your account has been moved to the <strong>{fallbackEditionName}</strong> plan. Some premium features may no longer be available. You can upgrade at any time to restore full access.",
                EmailTone.Brand
            )
            : Callout(
                "Your account access has been suspended. Your data is safe, but you will not be able to use premium features until payment is resolved.",
                EmailTone.Danger
            );

        var ctaText = isDowngrade ? "Upgrade Your Plan →" : "Reactivate Account →";

        var content =
            P($"Hi {Strong(userName)},")
            + P(
                $"The grace period for your {Em(editionName)} subscription for {Strong(tenantName)} has ended."
            )
            + actionSection
            + Button(billingUrl, ctaText, tone)
            + Muted("Need help? Reply to this email or contact our support team.");

        return Page(headerTitle, headerSubtext, content, logoUrl, preheader: headerSubtext);
    }
}
