using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// SET OVERRIDE COST HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Set or update the cost adjustment for a tenant feature override.</summary>
public sealed class SetOverrideCostCommandHandler : ICommandHandler<SetOverrideCostCommand>
{
    private readonly IOverrideCostRepository _costRepo;
    private readonly IFeatureOverrideRepository _overrideRepo;
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public SetOverrideCostCommandHandler(
        IOverrideCostRepository costRepo,
        IFeatureOverrideRepository overrideRepo,
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _costRepo = costRepo;
        _overrideRepo = overrideRepo;
        _subscriptionRepo = subscriptionRepo;
        _pricingService = pricingService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(SetOverrideCostCommand request, CancellationToken ct)
    {
        var overrideId = _idEncryption.Decrypt(request.OverrideId);
        if (overrideId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid override ID.");

        var existing = await _costRepo.GetByOverrideIdAsync(overrideId, ct);

        if (existing != null)
        {
            existing.AmountUsd = request.AmountUsd;
            existing.Reason = request.Reason;
        }
        else
        {
            var adjustment = new OverrideCostAdjustment
            {
                Id = Guid.NewGuid(),
                OverrideId = overrideId,
                AmountUsd = request.AmountUsd,
                Reason = request.Reason,
            };
            await _costRepo.UpsertAsync(adjustment, ct);
        }

        // Save changes to apply the override cost adjustment first
        await _unitOfWork.SaveChangesAsync(ct);

        // Fetch the corresponding feature override to get the TenantId
        var overrideEntity = await _overrideRepo.GetByIdAsync(overrideId, ct);
        if (overrideEntity != null)
        {
            var subscription = await _subscriptionRepo.GetActiveBaseAsync(
                overrideEntity.TenantId,
                ct
            );
            if (subscription != null)
            {
                // Recalculate pricing now that the override cost is updated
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
                    tracked.TotalAmount = Math.Max(0, pricing.TotalAmount - tracked.PromotionDiscount);
                    tracked.TotalAmountUsd = Math.Round(tracked.TotalAmount * tracked.ExchangeRateToUsd, 2);
                    await _unitOfWork.SaveChangesAsync(ct);
                }
            }
        }

        return Result.Success();
    }
}
