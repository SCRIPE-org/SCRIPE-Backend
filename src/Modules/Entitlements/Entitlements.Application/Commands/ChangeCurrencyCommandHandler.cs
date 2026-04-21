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
// CHANGE CURRENCY HANDLER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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

        // â”€â”€ PRESERVE existing promotion â€” subtract stored discount â”€â”€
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
