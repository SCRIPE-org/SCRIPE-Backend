
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Calculates subscription pricing based on edition prices, currency, and override adjustments.
/// Core logic: EditionPrice lookup â†’ explicit or converted â†’ adjust with overrides â†’ lock price.
/// </summary>
public interface ISubscriptionPricingService
{
    /// <summary>
    /// Calculate full pricing for a new or recalculated subscription.
    /// Resolution: Explicit price â†’ USD fallback conversion â†’ Free ($0).
    /// </summary>
    /// <param name="editionId">Edition to price</param>
    /// <param name="currency">Desired billing currency</param>
    /// <param name="type">Subscription type (determines billing cycle for lookup)</param>
    /// <param name="tenantId">Optional tenant ID (to include override cost adjustments)</param>
    /// <param name="ct">Cancellation token</param>
    Task<SubscriptionPricing> CalculateAsync(
        Guid editionId,
        Currency currency,
        SubscriptionType type,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Preview price in a specific currency (for UI currency picker, no override adjustments).
    /// Returns $0 for free editions.
    /// </summary>
    Task<decimal> PreviewInCurrencyAsync(
        Guid editionId,
        Currency targetCurrency,
        SubscriptionType type,
        CancellationToken ct = default
    );
}

/// <summary>
/// Result of a pricing calculation. All amounts are in the subscription's currency
/// unless explicitly noted (TotalAmountUsd, ExchangeRateToUsd).
/// </summary>
/// <param name="BaseAmount">Edition base price</param>
/// <param name="AdjustmentAmount">Sum of override cost adjustments (can be negative)</param>
/// <param name="TotalAmount">BaseAmount + AdjustmentAmount (never negative)</param>
/// <param name="TotalAmountUsd">TotalAmount converted to USD for reporting normalization</param>
/// <param name="ExchangeRateToUsd">Rate snapshot: 1 unit of Currency = X USD</param>
/// <param name="Currency">Billing currency</param>
/// <param name="BillingCycle">Resolved billing cycle</param>
/// <summary>
/// Represents the SubscriptionPricing type.
/// </summary>
public record SubscriptionPricing(
    decimal BaseAmount,
    decimal AdjustmentAmount,
    decimal TotalAmount,
    decimal TotalAmountUsd,
    decimal ExchangeRateToUsd,
    Currency Currency,
    BillingCycle BillingCycle
);
