

namespace Entitlements.Application.DTOs;

/// <summary>
/// Data needed to generate a professional subscription receipt/invoice.
/// Assembled by the query handler, consumed by the export service.
/// </summary>
public class SubscriptionReceiptData
{
    // ── Tenant ──
    public string TenantName { get; set; } = null!;
    public string TenantCode { get; set; } = null!;

    // ── Plan ──
    public string EditionName { get; set; } = null!;
    public string Type { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string Currency { get; set; } = "USD";
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }

    // ── Pricing breakdown ──
    public decimal BaseAmount { get; set; }
    public List<OverrideCostLineItem> OverrideLineItems { get; set; } = new();
    public decimal OverrideSubtotal { get; set; }

    // ── Promotion ──
    public string? PromotionName { get; set; }
    public decimal PromotionDiscount { get; set; }

    // ── Totals ──
    public decimal TotalAmount { get; set; }
    public decimal TotalAmountUsd { get; set; }
    public decimal ExchangeRateToUsd { get; set; }

    // ── Refund ──
    public string RefundType { get; set; } = "None";
    public decimal RefundAmount { get; set; }

    // ── Meta ──
    public DateTime GeneratedAt { get; set; }
    public string? GeneratedBy { get; set; }
}

/// <summary>
/// A single line item in the receipt for a feature override cost adjustment.
/// </summary>
public sealed record OverrideCostLineItem(
    string FeatureName,
    string OriginalValue,
    string OverrideValue,
    decimal CostAmountUsd,
    decimal CostInBillingCurrency,
    string? Reason
);
