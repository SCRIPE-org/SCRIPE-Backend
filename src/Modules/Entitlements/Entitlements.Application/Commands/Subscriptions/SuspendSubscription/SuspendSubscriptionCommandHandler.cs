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
using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.SuspendSubscription;

/// <summary>Handler for SuspendSubscriptionCommand - admin suspends a subscription.</summary>
/// <summary>
/// Represents the SuspendSubscriptionCommandHandler type.
/// </summary>
public sealed class SuspendSubscriptionCommandHandler
    : IRequestHandler<SuspendSubscriptionCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly ILogger<SuspendSubscriptionCommandHandler> _logger;
    private readonly IFallbackDowngradeService _fallbackService;
    private readonly IEditionRepository? _editionRepo;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public SuspendSubscriptionCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        IPublisher publisher,
        ILocalizer localizer,
        ILogger<SuspendSubscriptionCommandHandler> logger,
        IFallbackDowngradeService fallbackService,
        IEditionRepository? editionRepo = null,
        ITenantInfoResolver? tenantInfoResolver = null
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
        _editionRepo = editionRepo;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result> Handle(SuspendSubscriptionCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["error.invalidTenantId"]);
        var tenantId = decryptedTenantId.Value;

        if (await InternalProtectionGuard.IsInternalTenantAsync(tenantId, _tenantInfoResolver, ct))
            return InternalProtectionGuard.ForbiddenInternalSubscription(_l);

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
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

        if (subscription.Status == SubscriptionStatus.Suspended)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.alreadySuspended"]
            );

        if (
            subscription.Status == SubscriptionStatus.Canceled
            || subscription.Status == SubscriptionStatus.Expired
        )
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.cannotSuspendExpired"]
            );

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

            // If no valid fallback found, fall through to normal suspend
        }

        // -- NORMAL SUSPEND (existing behavior) --
        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        tracked.Status = SubscriptionStatus.Suspended;
        tracked.IsActive = false; // G2: mark inactive on suspend
        tracked.SuspensionReason = request.Reason;

        // -- Track refund --
        if (request.RefundType != RefundType.None)
        {
            tracked.RefundType = request.RefundType;
            tracked.RefundedAt = DateTime.UtcNow;
            tracked.RefundReason = request.Reason;
            tracked.RefundAmount = SubscriptionDateHelper.ResolveRefundAmount(
                tracked,
                request.RefundType,
                request.CustomRefundAmount
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        _logger.LogWarning(
            "Subscription {SubscriptionId} for tenant {TenantId} SUSPENDED. Reason: {Reason}",
            tracked.Id,
            tenantId,
            request.Reason
        );

        // Publish event to deactivate all tenant admins
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionSuspendedEvent>(
                new SubscriptionSuspendedEvent(TenantId: tenantId, Reason: request.Reason)
            ),
            ct
        );

        // C3: Publish event to clear feature permissions (no features active during suspension)
        await _publisher.Publish(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantId: tenantId,
                    EditionId: null,
                    EditionName: null,
                    EndDate: null,
                    EffectiveFeatures: new Dictionary<string, string>(),
                    SubscriptionStatus: "Suspended",
                    BundleExpansions: null
                )
            ),
            ct
        );

        return Result.Success();
    }
}
