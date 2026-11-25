using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions;
using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.CancelSubscription;

/// <summary>Handler for CancelSubscriptionCommand - permanently cancels.</summary>
/// <summary>
/// Represents the CancelSubscriptionCommandHandler type.
/// </summary>
public sealed class CancelSubscriptionCommandHandler
    : IRequestHandler<CancelSubscriptionCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ILogger<CancelSubscriptionCommandHandler> _logger;
    private readonly IFallbackDowngradeService _fallbackService;
    private readonly IEditionPromotionRepository _promoRepo;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IEditionRepository? _editionRepo;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IFeatureRepository? _featureRepo;

    public CancelSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        ILogger<CancelSubscriptionCommandHandler> logger,
        IFallbackDowngradeService fallbackService,
        IEditionPromotionRepository promoRepo,
        IFeatureOverrideRepository overrideRepo,
        IEditionRepository? editionRepo = null,
        ITenantInfoResolver? tenantInfoResolver = null,
        IFeatureRepository? featureRepo = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _publisher = publisher;
        _l = localizer;
        _logger = logger;
        _fallbackService = fallbackService;
        _promoRepo = promoRepo;
        _overrideRepo = overrideRepo;
        _editionRepo = editionRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _featureRepo = featureRepo;
    }

    public async Task<Result> Handle(CancelSubscriptionCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, _tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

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

        if (subscription == null && !string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var allSubs = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
            var lastCanceled = allSubs
                .Where(s => s.Status == SubscriptionStatus.Canceled && !s.IsDeleted)
                .OrderByDescending(s => s.EndDate ?? s.StartDate)
                .FirstOrDefault();
            if (lastCanceled != null)
            {
                return Result.Replay();
            }
        }

        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (
            await InternalProtectionGuard.IsInternalSubscriptionAsync(
                subscription,
                _tenantInfoResolver,
                _editionRepo,
                ct
            )
        )
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

        if (subscription.Status == SubscriptionStatus.Canceled)
        {
            if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
                return Result.Replay();

            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.alreadyCanceled"]
            );
        }

        // -- FALLBACK DOWNGRADE (ARCH-02: delegated to shared service) --
        if (request.UseFallback)
        {
            var fallbackResult = await _fallbackService.TryDowngradeToFallbackAsync(
                subscription,
                tenantId,
                request.RefundType,
                request.CustomRefundAmount,
                request.Reason,
                ct
            );

            if (fallbackResult.IsSuccess)
                return Result.Success();

            // If no valid fallback found, fall through to normal cancel
        }

        // -- NORMAL CANCEL (existing behavior) --
        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // Save original EndDate BEFORE mutation for pro-rata calc
        var originalEndDate = tracked.EndDate;

        tracked.Status = SubscriptionStatus.Canceled;
        tracked.IsActive = false; // G2: mark inactive on cancel
        tracked.EndDate = DateTime.UtcNow;

        // -- Track refund --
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

        // Soft-delete tenant overrides only when revoking the Base subscription (not an AddOn)
        var deletedCount =
            tracked.Type == SubscriptionType.AddOn
                ? 0
                : await _overrideRepo.SoftDeleteByTenantAsync(tenantId, ct);

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        _logger.LogWarning(
            "Subscription {SubscriptionId} for tenant {TenantId} CANCELED. Reason: {Reason}. {OverrideCount} override(s) soft-deleted.",
            tracked.Id,
            tenantId,
            request.Reason ?? "No reason provided",
            deletedCount
        );

        if (tracked.Type == SubscriptionType.AddOn && _editionRepo is not null)
        {
            var snapshot =
                await EffectiveFeatureMapBuilder.BuildTenantEffectiveFeaturesAsync(
                    tenantId,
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
                            TenantId: tenantId,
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
                return Result.Success();
            }
        }

        // Publish event to clear permissions (no edition active anymore)
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionCanceledEvent>(
                new SubscriptionCanceledEvent(TenantId: tenantId, Reason: request.Reason)
            ),
            ct
        );

        // Publish explicit Canceled status to clear feature permissions (fail-closed)
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: null,
                    EditionName: null,
                    EndDate: null,
                    EffectiveFeatures: new Dictionary<string, string>(),
                    SubscriptionStatus: "Canceled",
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}
