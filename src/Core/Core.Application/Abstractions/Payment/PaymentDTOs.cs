using Core.Domain.Enums;

namespace Core.Application.Abstractions.Payment;

// ═══════════════════════════════════════════════════════════════
// Tier 1 DTOs — Platform → Tenant Billing
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Request to create a hosted checkout session for a tenant subscribing to an edition.
/// </summary>
public record CreateCheckoutRequest(
    string CustomerId,
    Guid TenantId,
    Guid EditionId,
    string PriceId,
    string SuccessUrl,
    string CancelUrl,
    string? PromoCode = null,
    bool EnableTax = true,
    int? TrialDays = null,
    Dictionary<string, string>? Metadata = null);

/// <summary>Result of creating a checkout session.</summary>
public record CheckoutSessionResult(string SessionId, string Url);

/// <summary>Result of creating a billing portal session.</summary>
public record BillingPortalResult(string Url);

/// <summary>
/// Subscription data from the payment provider.
/// </summary>
public record PaymentSubscriptionResult(
    string Id,
    string Status,
    DateTime? CurrentPeriodStart,
    DateTime? CurrentPeriodEnd,
    string? LatestInvoiceId,
    string? DefaultPaymentMethodId,
    bool CancelAtPeriodEnd,
    Dictionary<string, string> Metadata);

/// <summary>Result of a refund operation.</summary>
public record RefundResult(string RefundId, string Status, decimal AmountRefunded, string Currency);

/// <summary>
/// Parsed webhook event from the payment provider.
/// Contains the event type, ID, and raw JSON for handler-specific deserialization.
/// </summary>
public record WebhookEventResult(
    string EventType,
    string EventId,
    string ObjectType,
    string RawJson);

/// <summary>Invoice data from the payment provider.</summary>
public record PaymentInvoiceResult(
    string Id,
    string? Number,
    string Status,
    decimal Subtotal,
    decimal Tax,
    decimal Total,
    string Currency,
    string? HostedInvoiceUrl,
    string? PdfUrl,
    DateTime Created,
    DateTime? PeriodStart,
    DateTime? PeriodEnd);

// ═══════════════════════════════════════════════════════════════
// Tier 2 DTOs — Tenant → End-User Billing (Stripe Connect)
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Request to create a checkout session on a connected account (Stripe Connect).
/// </summary>
public record CreateConnectedCheckoutRequest(
    string ConnectedAccountId,
    string CustomerId,
    Guid TenantId,
    Guid TenantPlanId,
    Guid UserId,
    string PriceId,
    string SuccessUrl,
    string CancelUrl,
    decimal PlatformFeePercent,
    decimal? PlatformFeeFixedCents = null,
    int? TrialDays = null);

/// <summary>Result of creating a Stripe Connect connected account.</summary>
public record ConnectedAccountResult(string AccountId);

/// <summary>Result of creating an onboarding link for a connected account.</summary>
public record AccountOnboardingResult(string Url, DateTime ExpiresAt);

/// <summary>Status of a Stripe Connected Account.</summary>
public record AccountStatusResult(
    string AccountId,
    bool ChargesEnabled,
    bool PayoutsEnabled,
    bool DetailsSubmitted,
    string? BusinessType,
    string? Country);

/// <summary>Balance of a connected account.</summary>
public record BalanceResult(decimal Available, decimal Pending, string Currency);

/// <summary>Payout information from a connected account.</summary>
public record PayoutResult(
    string Id,
    decimal Amount,
    string Currency,
    string Status,
    DateTime? ArrivalDate);

/// <summary>Platform fee transfer result.</summary>
public record TransferResult(string TransferId, decimal Amount, string Currency);
