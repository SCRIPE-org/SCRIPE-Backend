using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Services;

/// <summary>
/// Pricing calculation engine implementing the Hybrid pricing model:
///
/// 1. Look up EditionPrice for (edition, currency, billingCycle)
///    → If explicit price exists → use it (e.g. EUR Monthly = €950)
///    → If not found → look up USD price → convert via ICurrencyExchangeService
///    → If no USD price either → edition is free ($0)
///
/// 2. If tenant has overrides with OverrideCostAdjustments:
///    → Sum all AmountUsd values → convert from USD to billing currency
///
/// 3. TotalAmount = BaseAmount + AdjustmentAmount (clamped to ≥ 0)
///
/// 4. For trials: BaseAmount and TotalAmount are always $0
/// </summary>
public class SubscriptionPricingService : ISubscriptionPricingService
{
    private readonly IEditionPriceRepository _priceRepo;
    private readonly IOverrideCostRepository _overrideCostRepo;
    private readonly ICurrencyExchangeService _exchangeService;
    private readonly ILogger<SubscriptionPricingService> _logger;
    private readonly IEditionRepository _editionRepo;

    public SubscriptionPricingService(
        IEditionPriceRepository priceRepo,
        IOverrideCostRepository overrideCostRepo,
        ICurrencyExchangeService exchangeService,
        ILogger<SubscriptionPricingService> logger,
        IEditionRepository editionRepo
    )
    {
        _priceRepo = priceRepo;
        _overrideCostRepo = overrideCostRepo;
        _exchangeService = exchangeService;
        _logger = logger;
        _editionRepo = editionRepo;
    }

    public async Task<SubscriptionPricing> CalculateAsync(
        Guid editionId,
        Currency currency,
        SubscriptionType type,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var billingCycle = BillingCycleHelper.ToBillingCycle(type);

        // A3: Trials respect TrialIsFree and TrialDiscountPercent
        if (type == SubscriptionType.Trial)
        {
            var trialRate =
                currency == Currency.USD
                    ? 1.0m
                    : await _exchangeService.GetExchangeRateAsync(currency, Currency.USD);

            // Load edition to check trial pricing config
            var edition = await _editionRepo.GetByIdAsync(editionId, ct);
            if (edition == null || edition.TrialIsFree)
            {
                // Default: free trial
                return new SubscriptionPricing(
                    BaseAmount: 0m,
                    AdjustmentAmount: 0m,
                    TotalAmount: 0m,
                    TotalAmountUsd: 0m,
                    ExchangeRateToUsd: trialRate,
                    Currency: currency,
                    BillingCycle: billingCycle
                );
            }

            // Paid trial: apply discount to the monthly/yearly base price
            // Use Monthly billing cycle as the reference for trial pricing
            var trialBillingCycle = BillingCycle.Monthly;
            var trialBaseAmount = await ResolveBaseAmountAsync(
                editionId,
                currency,
                trialBillingCycle,
                ct
            );
            var discountPercent = (decimal)edition.TrialDiscountPercent;
            var discountedAmount = Math.Round(trialBaseAmount * (1m - discountPercent / 100m), 2);
            var trialTotalUsd = Math.Round(discountedAmount * trialRate, 2);

            return new SubscriptionPricing(
                BaseAmount: trialBaseAmount,
                AdjustmentAmount: -(trialBaseAmount - discountedAmount), // negative = discount
                TotalAmount: discountedAmount,
                TotalAmountUsd: trialTotalUsd,
                ExchangeRateToUsd: trialRate,
                Currency: currency,
                BillingCycle: trialBillingCycle
            );
        }

        // ── Step 1: Resolve base amount ──
        var baseAmount = await ResolveBaseAmountAsync(editionId, currency, billingCycle, ct);

        // ── Step 2: Calculate override adjustments ──
        decimal adjustmentAmount = 0m;
        if (tenantId.HasValue)
        {
            adjustmentAmount = await CalculateAdjustmentsAsync(tenantId.Value, currency, ct);
        }

        // ── Step 3: Calculate totals ──
        var totalAmount = Math.Max(0m, baseAmount + adjustmentAmount); // Never negative
        totalAmount = Math.Round(totalAmount, 2);

        // ── Step 4: Convert to USD for normalization ──
        var exchangeRateToUsd =
            currency == Currency.USD
                ? 1.0m
                : await _exchangeService.GetExchangeRateAsync(currency, Currency.USD);
        var totalAmountUsd = Math.Round(totalAmount * exchangeRateToUsd, 2);

        _logger.LogInformation(
            "Calculated pricing for Edition {EditionId}: Base={Base} {Currency}, "
                + "Adjustments={Adj}, Total={Total} ({TotalUsd} USD), Rate={Rate}",
            editionId,
            baseAmount,
            currency,
            adjustmentAmount,
            totalAmount,
            totalAmountUsd,
            exchangeRateToUsd
        );

        return new SubscriptionPricing(
            BaseAmount: baseAmount,
            AdjustmentAmount: adjustmentAmount,
            TotalAmount: totalAmount,
            TotalAmountUsd: totalAmountUsd,
            ExchangeRateToUsd: exchangeRateToUsd,
            Currency: currency,
            BillingCycle: billingCycle
        );
    }

    public async Task<decimal> PreviewInCurrencyAsync(
        Guid editionId,
        Currency targetCurrency,
        SubscriptionType type,
        CancellationToken ct = default
    )
    {
        if (type == SubscriptionType.Trial)
            return 0m;

        var billingCycle = BillingCycleHelper.ToBillingCycle(type);
        return await ResolveBaseAmountAsync(editionId, targetCurrency, billingCycle, ct);
    }

    /// <summary>
    /// Resolves the base price for an edition in a specific currency:
    /// 1. Look for explicit (edition, currency, cycle) price → use it
    /// 2. Look for explicit (edition, USD, cycle) price → convert to target currency
    /// 3. No price at all → edition is free → returns $0
    /// </summary>
    private async Task<decimal> ResolveBaseAmountAsync(
        Guid editionId,
        Currency currency,
        BillingCycle billingCycle,
        CancellationToken ct
    )
    {
        // Try explicit price for this currency
        var explicitPrice = await _priceRepo.GetAsync(editionId, currency, billingCycle, ct);
        if (explicitPrice != null)
            return explicitPrice.Amount;

        // Try USD fallback + convert
        if (currency != Currency.USD)
        {
            var usdPrice = await _priceRepo.GetAsync(editionId, Currency.USD, billingCycle, ct);
            if (usdPrice != null)
            {
                var converted = await _exchangeService.ConvertAsync(
                    usdPrice.Amount,
                    Currency.USD,
                    currency
                );
                _logger.LogDebug(
                    "No explicit {Currency} price for edition {EditionId}. "
                        + "Converted from USD {UsdAmount} → {ConvertedAmount} {Currency}",
                    currency,
                    editionId,
                    usdPrice.Amount,
                    converted,
                    currency
                );
                return converted;
            }
        }

        // No price found → free edition
        return 0m;
    }

    /// <summary>
    /// Sums all OverrideCostAdjustments for a tenant, converting from USD to billing currency.
    /// </summary>
    private async Task<decimal> CalculateAdjustmentsAsync(
        Guid tenantId,
        Currency currency,
        CancellationToken ct
    )
    {
        var adjustments = await _overrideCostRepo.GetByTenantAsync(tenantId, ct);
        if (adjustments.Count == 0)
            return 0m;

        var totalUsd = adjustments.Sum(a => a.AmountUsd);

        if (currency == Currency.USD)
            return Math.Round(totalUsd, 2);

        // Convert aggregate USD adjustment to target currency
        return await _exchangeService.ConvertAsync(totalUsd, Currency.USD, currency);
    }
}
