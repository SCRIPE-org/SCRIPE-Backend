using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Events;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Signup reconciliation sweep (R1) — the webhook-outage safety net.
///
/// Every 15 minutes, finds PendingPayment subscriptions whose checkout session was created
/// more than 10 minutes ago (GatewayCheckoutSessionId still set) and asks Stripe directly:
///   - session "complete"  → run the SAME activation as the webhook (idempotent):
///       activate subscription (Trialing/Active), grant permissions via SubscriptionChangedEvent,
///       publish SignupCheckoutCompletedEvent so Identity flips the SignupSession.
///   - session "expired"   → clear the correlation key + publish SignupCheckoutExpiredEvent
///       so Identity fails the session and releases the subdomain.
///   - session "open"      → leave it alone (user may still pay).
///
/// This is why the reaper job NEVER destroys a signup that has a checkout session ID:
/// only this sweep, after consulting Stripe, decides — a paid signup is never reaped (R8).
/// </summary>
public sealed class SignupReconciliationSweepJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SignupReconciliationSweepJob> _logger;

    public SignupReconciliationSweepJob(
        IServiceProvider serviceProvider,
        ILogger<SignupReconciliationSweepJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-signup-reconciliation-sweep";
    public string CronExpression => "*/15 * * * *"; // every 15 minutes (Signup:SweepIntervalMinutes)

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();
        var gatewayResolver = scope.ServiceProvider.GetRequiredService<IPaymentGatewayResolver>();
        var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var featureCache = scope.ServiceProvider.GetRequiredService<IFeatureCache>();
        var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
        var subscriptionRepo = scope.ServiceProvider.GetService<ISubscriptionRepository>();
        var overrideRepo = scope.ServiceProvider.GetService<IFeatureOverrideRepository>();
        var featureRepo = scope.ServiceProvider.GetService<IFeatureRepository>();

        // IgnoreQueryFilters: this job runs in its own DI scope (CreateScope, no HttpContext),
        // so EntitlementsDbContext's tenant global filter would otherwise only match
        // TenantId == null rows — silently skipping every real tenant's stale checkout sweep.
        var cutoff = DateTime.UtcNow.AddMinutes(-10);
        var stale = await db.Set<TenantSubscription>()
            .IgnoreQueryFilters()
            .Where(s =>
                !s.IsDeleted
                && s.Status == SubscriptionStatus.PendingPayment
                && s.GatewayCheckoutSessionId != null
                && s.CreatedAt < cutoff
            )
            .OrderBy(s => s.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

        if (stale.Count == 0)
            return;

        _logger.LogInformation(
            "[{JobId}] Sweeping {Count} stale pending checkout(s)...",
            JobId,
            stale.Count
        );

        IPaymentGateway gateway;
        try
        {
            gateway = gatewayResolver.Resolve(PaymentGatewayType.Stripe);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "[{JobId}] Stripe gateway unavailable — skipping sweep run",
                JobId
            );
            return;
        }

        var activated = 0;
        var expired = 0;

        foreach (var subscription in stale)
        {
            ct.ThrowIfCancellationRequested();

            GatewayCheckoutSessionInfo? session;
            try
            {
                session = await gateway.GetCheckoutSessionAsync(
                    subscription.GatewayCheckoutSessionId!,
                    ct
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "[{JobId}] Read-back failed for session {SessionId} — will retry next sweep",
                    JobId,
                    subscription.GatewayCheckoutSessionId
                );
                continue;
            }

            if (session == null)
                continue;

            switch (session.Status.ToLowerInvariant())
            {
                case "complete":
                {
                    var checkoutSessionId = subscription.GatewayCheckoutSessionId!;

                    subscription.GatewaySubscriptionId = session.GatewaySubscriptionId;
                    if (!string.IsNullOrEmpty(session.GatewayCustomerId))
                        subscription.GatewayCustomerId = session.GatewayCustomerId;

                    // Trial detection — same read-back the webhook uses
                    var isTrialing = false;
                    DateTime? trialEndsAt = null;
                    if (!string.IsNullOrEmpty(session.GatewaySubscriptionId))
                    {
                        var gatewaySub = await gateway.GetSubscriptionAsync(
                            session.GatewaySubscriptionId,
                            ct
                        );
                        if (
                            gatewaySub != null
                            && string.Equals(
                                gatewaySub.Status,
                                "trialing",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            isTrialing = true;
                            trialEndsAt = gatewaySub.TrialEnd;
                        }
                    }

                    subscription.Status = isTrialing
                        ? SubscriptionStatus.Trialing
                        : SubscriptionStatus.Active;
                    subscription.IsActive = true;
                    subscription.StartDate = DateTime.UtcNow;
                    if (isTrialing)
                        subscription.TrialEndsAt = trialEndsAt;
                    subscription.GatewayCheckoutSessionId = null;

                    await db.SaveChangesAsync(ct);

                    // Grant permissions — same unified effective feature builder as webhooks
                    if (subscriptionRepo is not null)
                    {
                        featureCache.InvalidateTenant(subscription.TenantId);
                        var snapshot =
                            await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
                                subscription.TenantId,
                                subscriptionRepo,
                                editionRepo,
                                overrideRepo,
                                featureRepo,
                                fallbackSubscription: subscription,
                                ct: ct
                            );
                        await publisher.Publish(
                            new DomainEventNotification<SubscriptionChangedEvent>(
                                new SubscriptionChangedEvent(
                                    TenantId: subscription.TenantId,
                                    EditionId: snapshot.BaseEditionId ?? subscription.EditionId,
                                    EditionName: snapshot.BaseEditionName,
                                    EndDate: snapshot.BaseEndDate ?? subscription.EndDate,
                                    EffectiveFeatures: snapshot.EffectiveFeatures,
                                    SubscriptionStatus: isTrialing ? "Trialing" : "Active"
                                )
                            ),
                            ct
                        );
                    }
                    else
                    {
                        featureCache.InvalidateTenant(subscription.TenantId);
                        var editionWithFeatures = await editionRepo.GetWithFeaturesAsync(
                            subscription.EditionId,
                            ct
                        );
                        var allFeatures = featureRepo is not null
                            ? await featureRepo.GetAllActiveAsync(ct)
                            : null;
                        var overrides = overrideRepo is not null
                            ? await overrideRepo.GetByTenantAsync(subscription.TenantId, ct)
                            : null;
                        var effectiveFeatures = EffectiveFeatureMapBuilder.Build(
                            editionWithFeatures,
                            overrides,
                            allFeatures: allFeatures
                        );

                        await publisher.Publish(
                            new DomainEventNotification<SubscriptionChangedEvent>(
                                new SubscriptionChangedEvent(
                                    TenantId: subscription.TenantId,
                                    EditionId: subscription.EditionId,
                                    EditionName: editionWithFeatures?.Name,
                                    EndDate: subscription.EndDate,
                                    EffectiveFeatures: effectiveFeatures,
                                    SubscriptionStatus: isTrialing ? "Trialing" : "Active"
                                )
                            ),
                            ct
                        );
                    }

                    await publisher.Publish(
                        new SignupCheckoutCompletedEvent(
                            TenantId: subscription.TenantId,
                            CheckoutSessionId: checkoutSessionId,
                            StripeSubscriptionId: session.GatewaySubscriptionId,
                            StripeCustomerId: session.GatewayCustomerId,
                            IsTrialing: isTrialing,
                            TrialEndsAt: trialEndsAt
                        ),
                        ct
                    );

                    activated++;
                    _logger.LogWarning(
                        "[{JobId}] Recovered PAID signup missed by webhooks: Subscription {SubscriptionId}, "
                            + "Tenant {TenantId}, session {SessionId}. OPS: verify webhook endpoint health.",
                        JobId,
                        subscription.Id,
                        subscription.TenantId,
                        checkoutSessionId
                    );
                    break;
                }

                case "expired":
                {
                    var checkoutSessionId = subscription.GatewayCheckoutSessionId!;
                    subscription.GatewayCheckoutSessionId = null;
                    await db.SaveChangesAsync(ct);

                    await publisher.Publish(new SignupCheckoutExpiredEvent(checkoutSessionId), ct);

                    expired++;
                    break;
                }

                // "open" — user may still complete it; leave for the next sweep
            }
        }

        if (activated > 0 || expired > 0)
        {
            _logger.LogInformation(
                "[{JobId}] Sweep done — activated={Activated}, expired={Expired}",
                JobId,
                activated,
                expired
            );
        }
    }
}
