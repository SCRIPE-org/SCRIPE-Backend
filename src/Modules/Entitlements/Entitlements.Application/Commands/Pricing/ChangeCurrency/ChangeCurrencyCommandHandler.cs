using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Pricing.ChangeCurrency;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Pricing.ChangeCurrency;

/// <summary>
/// Change the billing currency for a tenant's active subscription.
/// Recalculates all pricing (base + adjustments) in the new currency.
/// </summary>
public sealed class ChangeCurrencyCommandHandler : IRequestHandler<ChangeCurrencyCommand, Result>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ISubscriptionPricingService _pricingService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<ChangeCurrencyCommandHandler> _logger;
    private readonly IEditionRepository? _editionRepo;
    private readonly ITenantInfoResolver? _tenantInfoResolver;

    public ChangeCurrencyCommandHandler(
        ISubscriptionRepository subscriptionRepo,
        ISubscriptionPricingService pricingService,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<ChangeCurrencyCommandHandler> logger,
        IEditionRepository? editionRepo = null,
        ITenantInfoResolver? tenantInfoResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _pricingService = pricingService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
        _editionRepo = editionRepo;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result> Handle(ChangeCurrencyCommand request, CancellationToken ct)
    {
        var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");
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
            tracked.TotalAmountUsd = Math.Max(
                0,
                Math.Round(
                    pricing.TotalAmountUsd
                        - (tracked.PromotionDiscount * tracked.ExchangeRateToUsd),
                    2
                )
            );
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
