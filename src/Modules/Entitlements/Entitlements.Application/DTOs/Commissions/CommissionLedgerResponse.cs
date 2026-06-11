
using Core.Domain.Enums;

namespace Entitlements.Application.DTOs;

/// <summary>
/// Unified commission entry response — covers both:
///   • PlatformCommission (Stripe Connect, instant fee collection via application_fee_amount)
///   • CommissionLedgerEntry (PayPal / Paymob, post-billing invoicing flow)
/// </summary>
public record CommissionLedgerResponse(
    Guid Id,
    Guid TenantId,

    // Only present for post-billing (PayPal/Paymob) entries
    Guid? UserSubscriptionId,
    Guid? PaymentTransactionId,
    Guid? CommissionInvoiceId,

    // Gateway identification
    PaymentGatewayType Gateway,
    string GatewayTransactionId,

    // Financials
    decimal GrossAmount,
    decimal CommissionRate,
    decimal CommissionAmount,
    decimal NetAmount,           // Stripe Connect: GrossAmount - CommissionAmount; PostBilling: 0 until billed
    string Currency,

    // Lifecycle
    string Status,               // "Collected" (Stripe Connect) | "Unbilled"/"Invoiced"/"Paid"/"Waived" (PostBilling)
    string CollectionMethod,     // "Instant" = Stripe Connect; "PostBilling" = PayPal/Paymob

    // Optional Stripe-specific fields
    string? StripePaymentIntentId,

    string? Notes,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

