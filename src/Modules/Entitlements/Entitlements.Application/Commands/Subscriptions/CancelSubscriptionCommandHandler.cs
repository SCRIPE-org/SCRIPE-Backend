using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;
using Entitlements.Application.Commands;

namespace Entitlements.Application.Commands.Subscriptions;
/// <summary>Handler for CancelSubscriptionCommand â€ permanently cancels.</summary>
public sealed class CancelSubscriptionCommandHandler : ICommandHandler<CancelSubscriptionCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IEditionRepository _editionRepo;
    private readonly ILogger<CancelSubscriptionCommandHandler> _logger;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IEditionPromotionRepository _promoRepo;

    public CancelSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        IEditionRepository editionRepo,
        ILogger<CancelSubscriptionCommandHandler> logger,
        ISubscriptionPricingService pricingService,
        IFeatureOverrideRepository overrideRepo,
        IEditionPromotionRepository promoRepo
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _editionRepo = editionRepo;
        _logger = logger;
        _pricingService = pricingService;
        _overrideRepo = overrideRepo;
        _promoRepo = promoRepo;
    }

    public async Task<Result> Handle(CancelSubscriptionCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
        {
            // Also look for suspended subscriptions
            var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            subscription = allSubs
                .Where(s => s.Status == SubscriptionStatus.Suspended && !s.IsDeleted)
                .OrderByDescending(s => s.StartDate)
                .FirstOrDefault();
        }

        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (subscription.Status == SubscriptionStatus.Canceled)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.alreadyCanceled"]
            );

        // Ã¢â€â‚¬Ã¢â€â‚¬ FALLBACK DOWNGRADE LOGIC Ã¢â€â‚¬Ã¢â€â‚¬
        if (request.UseFallback)
        {
            var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
            if (edition?.FallbackEditionId != null)
            {
                var fallbackEdition = await _editionRepo.GetByIdAsync(
                    edition.FallbackEditionId.Value,
                    ct
                );
                if (
                    fallbackEdition != null
                    && !fallbackEdition.IsDeleted
                    && !fallbackEdition.IsRetired
                )
                {
                    // Cancel current subscription
                    var trackedCurrent = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
                    if (trackedCurrent != null)
                    {
                        // Ã¢â€â‚¬Ã¢â€â‚¬ Save original EndDate BEFORE mutation for pro-rata calc Ã¢â€â‚¬Ã¢â€â‚¬
                        var fbOriginalEndDate = trackedCurrent.EndDate;

                        trackedCurrent.Status = SubscriptionStatus.Canceled;
                        trackedCurrent.EndDate = DateTime.UtcNow;

                        // Track refund on the original subscription
                        if (request.RefundType != RefundType.None)
                        {
                            trackedCurrent.RefundType = request.RefundType;
                            trackedCurrent.RefundedAt = DateTime.UtcNow;
                            trackedCurrent.RefundReason = request.Reason;
                            trackedCurrent.RefundAmount =
                                SubscriptionDateHelper.ResolveRefundAmount(
                                    trackedCurrent,
                                    request.RefundType,
                                    request.CustomRefundAmount,
                                    fbOriginalEndDate
                                );
                        }
                    }

                    // Ã¢â€â‚¬Ã¢â€â‚¬ Soft-delete overrides AND their cost adjustments (tracked, not AsNoTracking) Ã¢â€â‚¬Ã¢â€â‚¬
                    await _overrideRepo.SoftDeleteByTenantAsync(tenantId, ct);

                    // Ã¢â€â‚¬Ã¢â€â‚¬ IMPORTANT: Flush soft-delete to DB so pricing query sees updated state Ã¢â€â‚¬Ã¢â€â‚¬
                    await _unitOfWork.SaveChangesAsync(ct);

                    // Calculate pricing for the fallback edition
                    var cfbPricing = await _pricingService.CalculateAsync(
                        fallbackEdition.Id,
                        subscription.Currency,
                        SubscriptionType.Lifetime,
                        tenantId,
                        ct
                    );

                    // Create new Lifetime subscription on fallback edition
                    var fallbackSub = new TenantSubscription
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        EditionId = fallbackEdition.Id,
                        Type = SubscriptionType.Lifetime,
                        Status = SubscriptionStatus.Active,
                        StartDate = DateTime.UtcNow,
                        EndDate = null,
                        IsActive = true,
                        ExpiryBehavior = ExpiryBehavior.Suspend,
                        // Pricing
                        Currency = cfbPricing.Currency,
                        BaseAmount = cfbPricing.BaseAmount,
                        AdjustmentAmount = cfbPricing.AdjustmentAmount,
                        TotalAmount = cfbPricing.TotalAmount,
                        TotalAmountUsd = cfbPricing.TotalAmountUsd,
                        ExchangeRateToUsd = cfbPricing.ExchangeRateToUsd,
                        // Downgrade tracking (?? preserves original plan through cascading downgrades)
                        DowngradedFromEditionId =
                            subscription.DowngradedFromEditionId ?? subscription.EditionId,
                        DowngradedFromType = subscription.DowngradedFromType ?? subscription.Type,
                        DowngradedFromEndDate =
                            subscription.DowngradedFromEndDate ?? subscription.EndDate,
                        DowngradedAt = subscription.DowngradedAt ?? DateTime.UtcNow,
                        // Ã¢â€â‚¬Ã¢â€â‚¬ CARRY PROMOTION from old sub so Restore can recover it Ã¢â€â‚¬Ã¢â€â‚¬
                        AppliedPromotionId = trackedCurrent?.AppliedPromotionId,
                        AppliedPromoCode = trackedCurrent?.AppliedPromoCode,
                        AppliedPromotionName = trackedCurrent?.AppliedPromotionName,
                        PromotionDiscount = trackedCurrent?.PromotionDiscount ?? 0m,
                    };

                    await _subscriptionRepo.AddAsync(fallbackSub, ct);
                    await _unitOfWork.SaveChangesAsync(ct);
                    _featureCache.InvalidateTenant(tenantId);

                    _logger.LogInformation(
                        "Subscription for tenant {TenantId} canceled and downgraded to fallback edition {FallbackEditionId}. Reason: {Reason}",
                        tenantId,
                        fallbackEdition.Id,
                        request.Reason ?? "No reason"
                    );

                    // Publish event to sync permissions to fallback edition features
                    var fallbackWithFeatures = await _editionRepo.GetWithFeaturesAsync(
                        fallbackEdition.Id,
                        ct
                    );
                    var features = new Dictionary<string, string>();
                    foreach (var ef in fallbackWithFeatures?.Features ?? new List<EditionFeature>())
                    {
                        if (!string.IsNullOrEmpty(ef.Feature?.Name))
                            features[ef.Feature.Name] = ef.Value;
                    }

                    await _publisher.Publish(
                        new DomainEventNotification<SubscriptionChangedEvent>(
                            new SubscriptionChangedEvent(
                                TenantId: tenantId,
                                EditionId: fallbackEdition.Id,
                                EditionName: fallbackEdition.Name,
                                EndDate: null,
                                EffectiveFeatures: features,
                                BundleExpansions: null
                            )
                        ),
                        ct
                    );

                    return Result.Success();
                }
            }
            // If no valid fallback found, fall through to normal cancel
        }

        // Ã¢â€â‚¬Ã¢â€â‚¬ NORMAL CANCEL (existing behavior) Ã¢â€â‚¬Ã¢â€â‚¬
        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Ã¢â€â‚¬Ã¢â€â‚¬ Save original EndDate BEFORE mutation for pro-rata calc Ã¢â€â‚¬Ã¢â€â‚¬
        var originalEndDate = tracked.EndDate;

        tracked.Status = SubscriptionStatus.Canceled;
        tracked.IsActive = false; // G2: mark inactive on cancel
        tracked.EndDate = DateTime.UtcNow;

        // Ã¢â€â‚¬Ã¢â€â‚¬ Track refund Ã¢â€â‚¬Ã¢â€â‚¬
        if (request.RefundType != RefundType.None)
        {
            tracked.RefundType = request.RefundType;
            tracked.RefundedAt = DateTime.UtcNow;
            tracked.RefundReason = request.Reason;
            tracked.RefundAmount = SubscriptionDateHelper.ResolveRefundAmount(
                tracked,
                request.RefundType,
                request.CustomRefundAmount,
                originalEndDate
            );
        }

        // B7: Decrement promo CurrentRedemptions so the slot is freed
        if (tracked.AppliedPromotionId.HasValue)
        {
            var promo = await _promoRepo.GetByIdAsync(tracked.AppliedPromotionId.Value, ct);
            if (promo != null && promo.CurrentRedemptions > 0)
            {
                promo.CurrentRedemptions--;
            }
        }

        // Ã¢â€â‚¬Ã¢â€â‚¬ Soft-delete all tenant overrides AND their cost adjustments (tracked, not AsNoTracking) Ã¢â€â‚¬Ã¢â€â‚¬
        var deletedCount = await _overrideRepo.SoftDeleteByTenantAsync(tenantId, ct);

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        _logger.LogWarning(
            "Subscription {SubscriptionId} for tenant {TenantId} CANCELED. Reason: {Reason}. {OverrideCount} override(s) soft-deleted.",
            tracked.Id,
            tenantId,
            request.Reason ?? "No reason provided",
            deletedCount
        );

        // Publish event to clear permissions (no edition active anymore)
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionCanceledEvent>(
                new SubscriptionCanceledEvent(TenantId: tenantId, Reason: request.Reason)
            ),
            ct
        );

        // Publish subscription changed event to clear feature permissions
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: null,
                    EditionName: null,
                    EndDate: null,
                    EffectiveFeatures: new Dictionary<string, string>(),
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}

