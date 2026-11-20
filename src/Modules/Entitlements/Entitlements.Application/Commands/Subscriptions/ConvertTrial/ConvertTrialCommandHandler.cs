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
using Entitlements.Application.Commands.Subscriptions.ConvertTrial;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Subscriptions.ConvertTrial;

/// <summary>Handler for ConvertTrialCommand â€ converts trial to a real paid plan.</summary>
/// <summary>
/// Represents the ConvertTrialCommandHandler type.
/// </summary>
public sealed class ConvertTrialCommandHandler : IRequestHandler<ConvertTrialCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public ConvertTrialCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer,
        ISubscriptionPricingService pricingService,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
        _pricingService = pricingService;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result> Handle(ConvertTrialCommand request, CancellationToken ct)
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

        // Can only convert Trial subscriptions
        if (subscription.Type != SubscriptionType.Trial)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.onlyTrialCanConvert"]
            );

        // Cannot convert to Trial again
        if (request.NewType == SubscriptionType.Trial)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["subscription.cannotConvertToTrial"]
            );

        // Get tracked entity
        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        // â”€â”€ CALCULATE PRICING (trials had $0 pricing, now we need real pricing) â”€â”€
        var pricing = await _pricingService.CalculateAsync(
            subscription.EditionId,
            subscription.Currency,
            request.NewType,
            tenantId,
            ct
        );

        // Convert: new type, new dates calculated from NOW
        // Paid plans require payment confirmation; free plans are immediately Active
        tracked.Type = request.NewType;
        tracked.Status =
            pricing.TotalAmount <= 0
                ? SubscriptionStatus.Active
                : SubscriptionStatus.PendingPayment;
        tracked.IsActive = pricing.TotalAmount <= 0; // Only active if free
        tracked.StartDate = DateTime.UtcNow; // Restart the clock
        tracked.EndDate = SubscriptionDateHelper.CalculateEndDate(request.NewType);
        tracked.TrialEndsAt = null; // Clear trial marker

        // â”€â”€ Pricing fields â”€â”€
        tracked.Currency = pricing.Currency;
        tracked.BaseAmount = pricing.BaseAmount;
        tracked.AdjustmentAmount = pricing.AdjustmentAmount;
        tracked.TotalAmount = pricing.TotalAmount;
        tracked.TotalAmountUsd = pricing.TotalAmountUsd;
        tracked.ExchangeRateToUsd = pricing.ExchangeRateToUsd;

        // â”€â”€ PRESERVE existing promotion - subtract stored discount â”€â”€
        if (tracked.PromotionDiscount > 0)
        {
            tracked.TotalAmount = Math.Max(0, tracked.TotalAmount - tracked.PromotionDiscount);
            tracked.TotalAmountUsd = Math.Max(
                0,
                Math.Round(
                    pricing.TotalAmountUsd
                        - (tracked.PromotionDiscount * tracked.ExchangeRateToUsd),
                    2
                )
            );
        }

        // Recalculate GracePeriodEndsAt for the paid plan
        var edition = await _editionRepo.GetByIdAsync(tracked.EditionId, ct);
        tracked.GracePeriodEndsAt =
            tracked.EndDate.HasValue && edition != null && edition.GracePeriodDays > 0
                ? tracked.EndDate.Value.AddDays(edition.GracePeriodDays)
                : null;

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        return Result.Success();
    }
}
