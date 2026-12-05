using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Events;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Services;

/// <inheritdoc />
/// <summary>
/// Represents the FallbackDowngradeService type.
/// </summary>
public sealed class FallbackDowngradeService : IFallbackDowngradeService
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IPublisher _publisher;
    private readonly ILogger<FallbackDowngradeService> _logger;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IFeatureRepository? _featureRepo;

    public FallbackDowngradeService(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ISubscriptionPricingService pricingService,
        IFeatureOverrideRepository overrideRepo,
        IPublisher publisher,
        ILogger<FallbackDowngradeService> logger,
        ITenantInfoResolver? tenantInfoResolver = null,
        IFeatureRepository? featureRepo = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _pricingService = pricingService;
        _overrideRepo = overrideRepo;
        _publisher = publisher;
        _logger = logger;
        _tenantInfoResolver = tenantInfoResolver;
        _featureRepo = featureRepo;
    }

    public async Task<Result> TryDowngradeToFallbackAsync(
        TenantSubscription subscription,
        Guid tenantId,
        RefundType refundType,
        decimal? customRefundAmount,
        string? reason,
        CancellationToken ct
    )
    {
        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, _tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription();

        // â”€â”€ Resolve fallback edition â”€â”€
        var edition = await _editionRepo.GetByIdAsync(subscription.EditionId, ct);
        if (edition?.IsInternal == true)
            return InternalProtectionGuard.ForbiddenInternalSubscription();
        if (edition?.FallbackEditionId == null)
            return Error.Validation("NO_FALLBACK", "No fallback edition configured");

        var fallbackEdition = await _editionRepo.GetByIdAsync(edition.FallbackEditionId.Value, ct);
        if (fallbackEdition == null || fallbackEdition.IsDeleted || fallbackEdition.IsRetired)
            return Error.Validation("FALLBACK_UNAVAILABLE", "Fallback edition is not available");

        // â”€â”€ Cancel current subscription (re-fetch tracked) â”€â”€
        var trackedCurrent = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (trackedCurrent != null)
        {
            // Save original EndDate BEFORE mutation for pro-rata calc
            var originalEndDate = trackedCurrent.EndDate;

            trackedCurrent.Status = SubscriptionStatus.Canceled;
            trackedCurrent.EndDate = DateTime.UtcNow;

            // Track refund on the original subscription
            if (refundType != RefundType.None)
            {
                trackedCurrent.RefundType = refundType;
                trackedCurrent.RefundedAt = DateTime.UtcNow;
                trackedCurrent.RefundReason = reason;
                trackedCurrent.RefundAmount = SubscriptionDateHelper.ResolveRefundAmount(
                    trackedCurrent,
                    refundType,
                    customRefundAmount,
                    originalEndDate
                );
            }
        }

        // â”€â”€ Soft-delete overrides AND cost adjustments (fallback = new edition, old overrides invalid) â”€â”€
        await _overrideRepo.SoftDeleteByTenantAsync(tenantId, ct);

        // â”€â”€ Flush soft-delete to DB so pricing query sees updated state â”€â”€
        await _unitOfWork.SaveChangesAsync(ct);

        var resolvedType = fallbackEdition.IsFree
            ? SubscriptionType.Free
            : SubscriptionType.Lifetime;

        // â”€â”€ Calculate pricing for the fallback edition â”€â”€
        var fbPricing = await _pricingService.CalculateAsync(
            fallbackEdition.Id,
            subscription.Currency,
            resolvedType,
            tenantId,
            ct
        );

        // â”€â”€ Create new Lifetime/Free subscription on fallback edition â”€â”€
        var fallbackSub = new TenantSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EditionId = fallbackEdition.Id,
            Type = resolvedType,
            Status = SubscriptionStatus.Active,
            StartDate = DateTime.UtcNow,
            EndDate = null, // Lifetime = no end
            IsActive = true,
            ExpiryBehavior = ExpiryBehavior.Suspend, // Fallback plan suspends on next downgrade
            // Pricing
            Currency = fbPricing.Currency,
            BaseAmount = fbPricing.BaseAmount,
            AdjustmentAmount = fbPricing.AdjustmentAmount,
            TotalAmount = fbPricing.TotalAmount,
            TotalAmountUsd = fbPricing.TotalAmountUsd,
            ExchangeRateToUsd = fbPricing.ExchangeRateToUsd,
            // Downgrade tracking (?? preserves original plan through cascading downgrades)
            DowngradedFromEditionId = subscription.DowngradedFromEditionId
                ?? subscription.EditionId,
            DowngradedFromType = subscription.DowngradedFromType ?? subscription.Type,
            DowngradedFromEndDate = subscription.DowngradedFromEndDate ?? subscription.EndDate,
            DowngradedAt = subscription.DowngradedAt ?? DateTime.UtcNow,
            // Carry promotion from old sub so Restore can recover it
            AppliedPromotionId = trackedCurrent?.AppliedPromotionId,
            AppliedPromoCode = trackedCurrent?.AppliedPromoCode,
            AppliedPromotionName = trackedCurrent?.AppliedPromotionName,
            PromotionDiscount = trackedCurrent?.PromotionDiscount ?? 0m,
        };

        await _subscriptionRepo.AddAsync(fallbackSub, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Subscription for tenant {TenantId} downgraded to fallback edition {FallbackEditionId}. Reason: {Reason}",
            tenantId,
            fallbackEdition.Id,
            reason ?? "N/A"
        );

        // Recompute merged effective features across fallback subscription + pack defaults + overrides
        await EffectiveFeatureMapBuilder.PublishTenantFeatureSyncAsync(
            tenantId,
            _subscriptionRepo,
            _editionRepo,
            _overrideRepo,
            _featureRepo,
            _featureCache,
            _publisher,
            fallbackSubscription: fallbackSub,
            ct: ct
        );

        return Result.Success();
    }
}
