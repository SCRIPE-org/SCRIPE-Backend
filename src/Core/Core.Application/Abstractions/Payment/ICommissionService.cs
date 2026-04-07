using Core.Domain.Enums;

namespace Core.Application.Abstractions.Payment;

/// <summary>
/// Calculates platform commission/fees for user subscription payments.
///
/// Resolution chain:
///   1. TenantOverride (per-tenant custom commission)
///   2. EditionOverride (per-edition custom commission)
///   3. PlatformDefault (from Stripe.PlatformFee config)
///
/// The commission is applied as Stripe's application_fee_amount during checkout.
/// </summary>
public interface ICommissionService
{
    /// <summary>
    /// Calculates the platform fee for a given charge amount.
    /// </summary>
    /// <param name="tenantId">Tenant receiving the payment</param>
    /// <param name="editionId">Edition the tenant subscribes to (for per-edition overrides)</param>
    /// <param name="chargeAmount">Total charge amount in the currency's smallest unit</param>
    /// <param name="currency">Payment currency</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Commission breakdown</returns>
    Task<CommissionResult> CalculateAsync(
        Guid tenantId,
        Guid? editionId,
        decimal chargeAmount,
        Currency currency,
        CancellationToken ct = default);
}

/// <summary>
/// Breakdown of platform commission for a charge.
/// </summary>
public record CommissionResult(
    /// <summary>Total platform fee amount (in currency's smallest unit)</summary>
    decimal PlatformFeeAmount,

    /// <summary>Amount the tenant receives after fee deduction</summary>
    decimal NetToTenant,

    /// <summary>Percentage applied</summary>
    decimal PercentApplied,

    /// <summary>Fixed amount applied (in currency's smallest unit)</summary>
    decimal FixedAmountApplied,

    /// <summary>Source of the commission rate (TenantOverride, EditionOverride, PlatformDefault)</summary>
    string Source);
