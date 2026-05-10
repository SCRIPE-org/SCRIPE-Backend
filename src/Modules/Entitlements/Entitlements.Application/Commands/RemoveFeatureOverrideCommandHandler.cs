using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


/// <summary>Handler for RemoveFeatureOverrideCommand.</summary>
public sealed class RemoveFeatureOverrideCommandHandler
    : ICommandHandler<RemoveFeatureOverrideCommand>
{
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IFeatureCache _featureCache;
    private readonly ILocalizer _l;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;

    public RemoveFeatureOverrideCommandHandler(
        IFeatureOverrideRepository overrideRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        IFeatureCache featureCache,
        ILocalizer localizer,
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService
    )
    {
        _overrideRepo = overrideRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _featureCache = featureCache;
        _l = localizer;
        _subscriptionRepo = subscriptionRepo;
        _pricingService = pricingService;
    }

    public async Task<Result> Handle(RemoveFeatureOverrideCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var featureId = _idEncryption.Decrypt(request.FeatureId);

        if (tenantId == Guid.Empty || featureId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant or feature ID.");

        var existing = await _overrideRepo.GetByTenantAndFeatureAsync(
            tenantId, featureId, false, ct
        );
        if (existing == null)
            return Error.NotFound(ErrorCodes.NotFound, "Override not found.");

        // Get tracked entity (with its CostAdjustment loaded)
        var tracked = await _overrideRepo.GetTrackedByIdAsync(existing.Id, false, ct);
        if (tracked != null)
        {
            // Soft-delete the override
            tracked.IsDeleted = true;
            tracked.DeletedAt = DateTime.UtcNow;

            // Cascade soft-delete the linked CostAdjustment (if any)
            // This ensures CalculateAsync won't pick up a ghost cost for a deleted override
            if (tracked.CostAdjustment != null && !tracked.CostAdjustment.IsDeleted)
            {
                tracked.CostAdjustment.IsDeleted = true;
                tracked.CostAdjustment.DeletedAt = DateTime.UtcNow;
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
        _featureCache.InvalidateTenant(tenantId);

        // Recalculate subscription pricing (cost adjustment was just removed)
        await RecalculateSubscriptionAsync(tenantId, ct);

        return Result.Success();
    }

    /// <summary>Recalculate the active subscription's totals after an override change.</summary>
    private async Task RecalculateSubscriptionAsync(Guid tenantId, CancellationToken ct)
    {
        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return;

        var pricing = await _pricingService.CalculateAsync(
            subscription.EditionId,
            subscription.Currency,
            subscription.Type,
            tenantId,
            ct
        );

        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked != null)
        {
            tracked.AdjustmentAmount = pricing.AdjustmentAmount;
            tracked.ExchangeRateToUsd = pricing.ExchangeRateToUsd; // A5: use fresh exchange rate
            tracked.TotalAmount = Math.Max(0, pricing.TotalAmount - tracked.PromotionDiscount);
            tracked.TotalAmountUsd = Math.Round(tracked.TotalAmount * pricing.ExchangeRateToUsd, 2);
            await _unitOfWork.SaveChangesAsync(ct);
        }
    }
}
