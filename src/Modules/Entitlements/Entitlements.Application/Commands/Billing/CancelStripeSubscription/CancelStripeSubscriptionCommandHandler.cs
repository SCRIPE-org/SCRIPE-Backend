using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Events;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Billing.CancelStripeSubscription;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Billing.CancelStripeSubscription;

/// <summary>
/// Cancels a tenant's Stripe subscription.
/// If immediately = true: cancel now, set status to Canceled.
/// If immediately = false: Stripe will cancel at end of current billing period.
/// </summary>
public sealed class CancelStripeSubscriptionCommandHandler
    : IRequestHandler<CancelStripeSubscriptionCommand, Result>
{
    private readonly IPaymentGatewayResolver _gatewayResolver;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly IEditionRepository _editionRepo;
    private readonly ILogger<CancelStripeSubscriptionCommandHandler> _logger;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IFeatureOverrideRepository? _overrideRepo;
    private readonly IFeatureRepository? _featureRepo;

    public CancelStripeSubscriptionCommandHandler(
        IPaymentGatewayResolver gatewayResolver,
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        IEditionRepository editionRepo,
        ILogger<CancelStripeSubscriptionCommandHandler> logger,
        ITenantInfoResolver? tenantInfoResolver = null,
        IFeatureOverrideRepository? overrideRepo = null,
        IFeatureRepository? featureRepo = null
    )
    {
        _gatewayResolver = gatewayResolver;
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _editionRepo = editionRepo;
        _logger = logger;
        _tenantInfoResolver = tenantInfoResolver;
        _overrideRepo = overrideRepo;
        _featureRepo = featureRepo;
    }

    public async Task<Result> Handle(CancelStripeSubscriptionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantId == null)
            return Result.Failure(Error.Validation("Billing.InvalidTenantId", "Invalid tenant ID"));

        if (
            await InternalProtectionGuard.IsInternalTenantAsync(
                tenantId.Value,
                _tenantInfoResolver,
                ct
            )
        )
            return InternalProtectionGuard.ForbiddenInternalSubscription();

        // Find subscription with a Stripe subscription ID (AsNoTracking — read-only lookup)
        var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId.Value, ct);
        var match = allSubs.FirstOrDefault(s =>
            !string.IsNullOrEmpty(s.GatewaySubscriptionId)
            && !s.IsDeleted
            && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
        );

        if (match == null)
        {
            return Result.Failure(
                Error.NotFound(
                    "Billing.NoStripeSubscription",
                    "No active Stripe subscription found for this tenant."
                )
            );
        }

        // Call the correct payment gateway to cancel
        var gateway = _gatewayResolver.Resolve(match.PaymentGateway);
        var success = await gateway.CancelSubscriptionAsync(
            match.GatewaySubscriptionId!,
            request.Immediately,
            ct
        );

        if (!success)
        {
            return Result.Failure(
                Error.Problem(
                    "Billing.CancelFailed",
                    "Failed to cancel Stripe subscription. Check gateway logs."
                )
            );
        }

        // If immediate, re-fetch with tracking and update local status
        if (request.Immediately)
        {
            // H-02 fix: Re-fetch with tracking to avoid AsNoTracking silent no-op
            var tracked = await _subscriptionRepo.GetByIdAsync(match.Id, ct);
            if (tracked != null)
            {
                tracked.Status = SubscriptionStatus.Canceled;
                tracked.IsActive = false;
                tracked.EndDate = DateTime.UtcNow;
                await _unitOfWork.SaveChangesAsync(ct);

                // Recompute remaining subscriptions (e.g. Base remains active after AddOn cancel) or wipe fail-closed
                _featureCache.InvalidateTenant(tenantId.Value);
                var snapshot =
                    await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
                        tenantId.Value,
                        _subscriptionRepo,
                        _editionRepo,
                        _overrideRepo,
                        _featureRepo,
                        ct: ct
                    );
                if (snapshot.BaseEditionId.HasValue)
                {
                    await _publisher.Publish(
                        new DomainEventNotification<SubscriptionChangedEvent>(
                            new SubscriptionChangedEvent(
                                TenantId: tenantId.Value,
                                EditionId: snapshot.BaseEditionId,
                                EditionName: snapshot.BaseEditionName,
                                EndDate: snapshot.BaseEndDate,
                                EffectiveFeatures: snapshot.EffectiveFeatures,
                                SubscriptionStatus: snapshot.SubscriptionStatus,
                                BundleExpansions: null
                            )
                        ),
                        ct
                    );
                }
                else
                {
                    await _publisher.Publish(
                        new DomainEventNotification<SubscriptionChangedEvent>(
                            new SubscriptionChangedEvent(
                                TenantId: tenantId.Value,
                                EditionId: null,
                                EditionName: null,
                                EndDate: DateTime.UtcNow,
                                EffectiveFeatures: new Dictionary<string, string>(),
                                SubscriptionStatus: "Canceled",
                                BundleExpansions: null
                            )
                        ),
                        ct
                    );
                }
            }
        }

        _logger.LogInformation(
            "Stripe subscription {StripeSubId} canceled for Tenant {TenantId} (immediate: {Immediately})",
            match.GatewaySubscriptionId,
            tenantId.Value,
            request.Immediately
        );

        return Result.Success();
    }
}
