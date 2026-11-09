using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Overrides.RemoveOverrideCost;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Overrides.RemoveOverrideCost;

/// <summary>Remove a cost adjustment from an override.</summary>
/// <summary>
/// Represents the RemoveOverrideCostCommandHandler type.
/// </summary>
public sealed class RemoveOverrideCostCommandHandler
    : IRequestHandler<RemoveOverrideCostCommand, Result>
{
    private readonly IOverrideCostRepository _costRepo;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;

    public RemoveOverrideCostCommandHandler(
        IOverrideCostRepository costRepo,
        IFeatureOverrideRepository overrideRepo,
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork
    )
    {
        _costRepo = costRepo;
        _overrideRepo = overrideRepo;
        _subscriptionRepo = subscriptionRepo;
        _pricingService = pricingService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(RemoveOverrideCostCommand request, CancellationToken ct)
    {
        var decryptedOverrideId = _idEncryption.TryDecrypt(request.OverrideId);
        if (decryptedOverrideId is null || decryptedOverrideId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid override ID.");
        var overrideId = decryptedOverrideId.Value;

        // Need the feature override entity to find the TenantId BEFORE we delete the cost
        var overrideEntity = await _overrideRepo.GetByIdAsync(overrideId, ct);

        await _costRepo.DeleteAsync(overrideId, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        if (overrideEntity != null)
        {
            var subscription = await _subscriptionRepo.GetActiveBaseAsync(
                overrideEntity.TenantId,
                ct
            );
            if (subscription != null)
            {
                // Recalculate pricing now that the override cost is deleted
                var pricing = await _pricingService.CalculateAsync(
                    subscription.EditionId,
                    subscription.Currency,
                    subscription.Type,
                    overrideEntity.TenantId,
                    ct
                );

                var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
                if (tracked != null)
                {
                    tracked.AdjustmentAmount = pricing.AdjustmentAmount;
                    tracked.TotalAmount = Math.Max(
                        0,
                        pricing.TotalAmount - tracked.PromotionDiscount
                    );
                    tracked.TotalAmountUsd = Math.Round(
                        tracked.TotalAmount * tracked.ExchangeRateToUsd,
                        2
                    );
                    await _unitOfWork.SaveChangesAsync(ct);
                }
            }
        }

        return Result.Success();
    }
}
