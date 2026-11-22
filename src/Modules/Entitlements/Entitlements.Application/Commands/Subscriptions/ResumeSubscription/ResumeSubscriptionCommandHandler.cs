// FILE-EXCEPTION: file length
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.ResumeSubscription;

/// <summary>Handler for ResumeSubscriptionCommand â€ lifts suspension or restores from downgrade.</summary>
/// <summary>
/// Represents the ResumeSubscriptionCommandHandler type.
/// </summary>
public sealed class ResumeSubscriptionCommandHandler
    : IRequestHandler<ResumeSubscriptionCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ILogger<ResumeSubscriptionCommandHandler> _logger;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public ResumeSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        ILogger<ResumeSubscriptionCommandHandler> logger,
        ISubscriptionPricingService pricingService,
        IFeatureOverrideRepository overrideRepo,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _logger = logger;
        _pricingService = pricingService;
        _overrideRepo = overrideRepo;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result> Handle(ResumeSubscriptionCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, _tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

        // â”€â”€ PATH 1: RESTORE FROM DOWNGRADE â”€â”€
        // Check if the active subscription is a downgraded fallback (Active + DowngradedFromEditionId)
        var activeBase = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (activeBase?.DowngradedFromEditionId != null)
        {
            return await RestoreFromDowngradeAsync(activeBase, tenantId, request.OverrideType, ct);
        }

        // â”€â”€ PATH 2: RESUME FROM SUSPEND (existing behavior) â”€â”€
        var subscription = activeBase;
        if (subscription == null)
        {
            // Look for suspended subscriptions (GetActiveBaseAsync only returns Active/Trialing)
            var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            subscription = allSubs
                .Where(s => s.Status == SubscriptionStatus.Suspended && !s.IsDeleted)
                .OrderByDescending(s => s.StartDate)
                .FirstOrDefault();
        }

        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (subscription.Status != SubscriptionStatus.Suspended)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.onlyCanResumeSuspended"]
            );

        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Check if subscription has expired while suspended
        if (tracked.EndDate.HasValue && tracked.EndDate.Value < DateTime.UtcNow)
        {
            tracked.Status = SubscriptionStatus.Expired;
            await _unitOfWork.SaveChangesAsync(ct);
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.expiredWhileSuspended"]
            );
        }

        tracked.Status = tracked.TrialEndsAt.HasValue
            ? SubscriptionStatus.Trialing
            : SubscriptionStatus.Active;
        tracked.SuspensionReason = null;

        tracked.IsActive = true; // G2: re-activate on resume

        // NOTE: Refund tracking is PRESERVED on resume â€ the refund was already
        // issued during suspension and must remain in history for revenue reports.

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        // Publish event to reactivate all tenant admins and clear tenant suspension
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionResumedEvent>(
                new SubscriptionResumedEvent(TenantId: tenantId)
            ),
            ct
        );

        // C1: Re-sync permissions â€ publish SubscriptionChangedEvent with current edition features
        var edition = await _editionRepo.GetWithFeaturesAsync(tracked.EditionId, ct);
        var effectiveFeatures = new Dictionary<string, string>();
        if (edition?.Features != null)
        {
            foreach (var ef in edition.Features)
            {
                if (!string.IsNullOrEmpty(ef.Feature?.Name))
                    effectiveFeatures[ef.Feature.Name] = ef.Value;
            }
        }

        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: tracked.EditionId,
                    EditionName: edition?.Name,
                    EndDate: tracked.EndDate,
                    EffectiveFeatures: effectiveFeatures,
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }

    /// <summary>
    /// Restores a tenant from a downgraded fallback plan to their original plan.
    /// Cancels the fallback sub and creates a new sub on the original edition.
    /// </summary>
    private async Task<Result> RestoreFromDowngradeAsync(
        TenantSubscription fallbackSub,
        Guid tenantId,
        SubscriptionType? overrideType,
        CancellationToken ct
    )
    {
        // Validate original edition still exists and is available
        var originalEdition = await _editionRepo.GetByIdAsync(
            fallbackSub.DowngradedFromEditionId!.Value,
            ct
        );
        if (originalEdition == null || originalEdition.IsDeleted || originalEdition.IsRetired)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Original edition is no longer available. Please assign a new plan instead."
            );
        }

        var restoreType =
            overrideType ?? fallbackSub.DowngradedFromType ?? SubscriptionType.Monthly;

        // Calculate end date based on subscription type
        DateTime? endDate = restoreType switch
        {
            SubscriptionType.Monthly => DateTime.UtcNow.AddMonths(1),
            SubscriptionType.Yearly => DateTime.UtcNow.AddYears(1),
            SubscriptionType.Lifetime => null,
            SubscriptionType.Free => null,
            _ => DateTime.UtcNow.AddMonths(1), // Default to monthly
        };

        // Cancel the fallback subscription
        var trackedFallback = await _subscriptionRepo.GetByIdAsync(fallbackSub.Id, ct);
        if (trackedFallback != null)
        {
            trackedFallback.Status = SubscriptionStatus.Canceled;
            trackedFallback.EndDate = DateTime.UtcNow;
        }

        // â”€â”€ UNDELETE soft-deleted overrides before pricing â”€â”€
        // These were soft-deleted during cancel/suspend fallback and need to be recovered
        await _overrideRepo.UndeleteByTenantAsync(tenantId, ct);

        // â”€â”€ IMPORTANT: Flush undelete to DB so pricing query sees restored overrides â”€â”€
        await _unitOfWork.SaveChangesAsync(ct);

        // â”€â”€ Find the original subscription to revive it rather than creating a new one (prevents duplicate revenue KPIs) â”€â”€
        var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
        var originalSubInfo = allSubs
            .Where(s =>
                s.EditionId == originalEdition.Id && s.Status == SubscriptionStatus.Canceled
            )
            .OrderByDescending(s => s.DowngradedAt ?? s.EndDate ?? DateTime.MinValue)
            .FirstOrDefault();

        TenantSubscription? originalSub = null;
        if (originalSubInfo != null)
        {
            originalSub = await _subscriptionRepo.GetByIdAsync(originalSubInfo.Id, ct);
        }

        if (originalSub != null)
        {
            // â”€â”€ REVIVE EXISTING SUBSCRIPTION â”€â”€
            originalSub.Status = SubscriptionStatus.Active;
            originalSub.IsActive = true; // G2: re-activate on restore
            originalSub.Type = restoreType;
            originalSub.StartDate = DateTime.UtcNow; // A4: reset start date for new billing period
            originalSub.EndDate = endDate; // Start a new billing cycle as requested
            originalSub.ExpiryBehavior = ExpiryBehavior.Fallback;

            originalSub.GracePeriodEndsAt =
                endDate.HasValue && originalEdition.GracePeriodDays > 0
                    ? endDate.Value.AddDays(originalEdition.GracePeriodDays)
                    : null;

            // Clear downgrade tracking
            originalSub.DowngradedAt = null;
            originalSub.DowngradedFromEditionId = null;
            originalSub.DowngradedFromType = null;
            originalSub.DowngradedFromEndDate = null;

            // We do NOT modify TotalAmount/TotalAmountUsd so that Gross Revenue remains accurate (only collected once).
            // MRR will inherently remain correct because TotalAmountUsd exists.
        }
        else
        {
            // â”€â”€ CALCULATE PRICING for the restored edition (fallback if original not found) â”€â”€
            var restorePricing = await _pricingService.CalculateAsync(
                originalEdition.Id,
                fallbackSub.Currency,
                restoreType,
                tenantId,
                ct
            );

            // Create new subscription on the original edition
            var restoredSub = new TenantSubscription
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EditionId = originalEdition.Id,
                Type = restoreType,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow,
                EndDate = endDate,
                IsActive = true,
                ExpiryBehavior = ExpiryBehavior.Fallback,
                GracePeriodEndsAt =
                    endDate.HasValue && originalEdition.GracePeriodDays > 0
                        ? endDate.Value.AddDays(originalEdition.GracePeriodDays)
                        : null,
                // Pricing
                Currency = restorePricing.Currency,
                BaseAmount = restorePricing.BaseAmount,
                AdjustmentAmount = restorePricing.AdjustmentAmount,
                TotalAmount = restorePricing.TotalAmount,
                TotalAmountUsd = restorePricing.TotalAmountUsd,
                ExchangeRateToUsd = restorePricing.ExchangeRateToUsd,
                // Preserve Promotion
                AppliedPromotionId = trackedFallback?.AppliedPromotionId,
                AppliedPromoCode = trackedFallback?.AppliedPromoCode,
                AppliedPromotionName = trackedFallback?.AppliedPromotionName,
                PromotionDiscount = trackedFallback?.PromotionDiscount ?? 0m,
            };

            if (restoredSub.PromotionDiscount > 0)
            {
                restoredSub.TotalAmount = Math.Max(
                    0,
                    restoredSub.TotalAmount - restoredSub.PromotionDiscount
                );
                restoredSub.TotalAmountUsd = Math.Max(
                    0,
                    Math.Round(
                        restorePricing.TotalAmountUsd
                            - (restoredSub.PromotionDiscount * restoredSub.ExchangeRateToUsd),
                        2
                    )
                );
            }

            await _subscriptionRepo.AddAsync(restoredSub, ct);
        }
        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        _logger.LogInformation(
            "Subscription for tenant {TenantId} restored from fallback to original edition {EditionId} ({Type})",
            tenantId,
            originalEdition.Id,
            restoreType
        );

        // Publish SubscriptionChangedEvent to re-sync permissions with the original edition
        var editionWithFeatures = await _editionRepo.GetWithFeaturesAsync(originalEdition.Id, ct);
        var features = new Dictionary<string, string>();
        foreach (var ef in editionWithFeatures?.Features ?? new List<EditionFeature>())
        {
            if (!string.IsNullOrEmpty(ef.Feature?.Name))
                features[ef.Feature.Name] = ef.Value;
        }

        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: originalEdition.Id,
                    EditionName: originalEdition.Name,
                    EndDate: endDate,
                    EffectiveFeatures: features,
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}
