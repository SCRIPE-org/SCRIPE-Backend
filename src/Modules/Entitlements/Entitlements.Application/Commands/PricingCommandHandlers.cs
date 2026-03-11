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

// ═══════════════════════════════════════════════════════════════
// SET EDITION PRICES HANDLER
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Batch set prices for an edition. Replaces all existing prices for the edition
/// with the provided set (upsert matching, delete unmentioned).
/// </summary>
public sealed class SetEditionPricesCommandHandler : ICommandHandler<SetEditionPricesCommand>
{
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<SetEditionPricesCommandHandler> _logger;

    public SetEditionPricesCommandHandler(
        IEditionPriceRepository priceRepo,
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<SetEditionPricesCommandHandler> logger
    )
    {
        _priceRepo = priceRepo;
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(SetEditionPricesCommand request, CancellationToken ct)
    {
        var editionId = _idEncryption.Decrypt(request.EditionId);
        if (editionId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid edition ID.");

        var edition = await _editionRepo.GetByIdAsync(editionId, ct);
        if (edition == null || edition.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        // Validate: no duplicate (currency, cycle) pairs
        var duplicates = request
            .Prices.GroupBy(p => (p.Currency, p.BillingCycle))
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key.Currency}/{g.Key.BillingCycle}")
            .ToList();

        if (duplicates.Count > 0)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Duplicate price entries: {string.Join(", ", duplicates)}"
            );

        // Validate: no negative amounts
        var negatives = request.Prices.Where(p => p.Amount < 0).ToList();
        if (negatives.Count > 0)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Price amounts cannot be negative."
            );

        // Delete existing prices and insert new set
        await _priceRepo.DeleteByEditionAsync(editionId, ct);

        foreach (var entry in request.Prices)
        {
            var price = new EditionPrice
            {
                Id = Guid.NewGuid(),
                EditionId = editionId,
                Currency = entry.Currency,
                BillingCycle = entry.BillingCycle,
                Amount = entry.Amount,
            };
            await _priceRepo.UpsertAsync(price, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Set {Count} prices for edition {EditionId} ({EditionName})",
            request.Prices.Count,
            editionId,
            edition.Name
        );

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// SET OVERRIDE COST HANDLER
// ═══════════════════════════════════════════════════════════════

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

// ═══════════════════════════════════════════════════════════════
// REMOVE OVERRIDE COST HANDLER
// ═══════════════════════════════════════════════════════════════

/// <summary>Remove a cost adjustment from an override.</summary>
public sealed class RemoveOverrideCostCommandHandler : ICommandHandler<RemoveOverrideCostCommand>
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
        var overrideId = _idEncryption.Decrypt(request.OverrideId);
        if (overrideId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid override ID.");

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
                    tracked.TotalAmount = Math.Max(0, pricing.TotalAmount - tracked.PromotionDiscount);
                    tracked.TotalAmountUsd = Math.Round(tracked.TotalAmount * tracked.ExchangeRateToUsd, 2);
                    await _unitOfWork.SaveChangesAsync(ct);
                }
            }
        }

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// CHANGE CURRENCY HANDLER
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Change the billing currency for a tenant's active subscription.
/// Recalculates all pricing (base + adjustments) in the new currency.
/// </summary>
public sealed class ChangeCurrencyCommandHandler : ICommandHandler<ChangeCurrencyCommand>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<ChangeCurrencyCommandHandler> _logger;

    public ChangeCurrencyCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<ChangeCurrencyCommandHandler> logger
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _pricingService = pricingService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(ChangeCurrencyCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");

        var subscription = await _subscriptionRepo.GetActiveBaseAsync(tenantId, ct);
        if (subscription == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        if (subscription.Currency == request.NewCurrency)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Subscription is already in this currency."
            );

        // Recalculate pricing in the new currency
        var pricing = await _pricingService.CalculateAsync(
            subscription.EditionId,
            request.NewCurrency,
            subscription.Type,
            tenantId,
            ct
        );

        // Get tracked entity and update
        var tracked = await _subscriptionRepo.GetByIdAsync(subscription.Id, ct);
        if (tracked == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("subscription"));

        tracked.Currency = pricing.Currency;
        tracked.BaseAmount = pricing.BaseAmount;
        tracked.AdjustmentAmount = pricing.AdjustmentAmount;
        tracked.TotalAmount = pricing.TotalAmount;
        tracked.TotalAmountUsd = pricing.TotalAmountUsd;
        tracked.ExchangeRateToUsd = pricing.ExchangeRateToUsd;

        // ── PRESERVE existing promotion — subtract stored discount ──
        if (tracked.PromotionDiscount > 0)
        {
            tracked.TotalAmount = Math.Max(0, tracked.TotalAmount - tracked.PromotionDiscount);
            tracked.TotalAmountUsd = Math.Max(0, Math.Round(
                pricing.TotalAmountUsd - (tracked.PromotionDiscount * tracked.ExchangeRateToUsd), 2));
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Changed currency for tenant {TenantId} subscription to {Currency}. "
                + "New total: {Amount} {Currency} ({AmountUsd} USD)",
            tenantId,
            request.NewCurrency,
            pricing.TotalAmount,
            request.NewCurrency,
            pricing.TotalAmountUsd
        );

        return Result.Success();
    }
}
