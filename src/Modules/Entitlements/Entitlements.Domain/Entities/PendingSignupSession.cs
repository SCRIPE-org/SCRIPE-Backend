namespace Entitlements.Domain.Entities;

/// <summary>
/// Bridges the signup plans page → payment checkout → tenant provisioning.
/// Created when a prospective customer starts a checkout session, updated when
/// the webhook confirms payment and tenant provisioning completes.
/// </summary>
public class PendingSignupSession : AuditableEntity<Guid>
{
    /// <summary>Gateway checkout session/order ID (e.g. Stripe "cs_test_..." or Paymob order id).</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Gateway used for this pending signup session ("Stripe" | "Paymob").</summary>
    public string PaymentGateway { get; set; } = "Stripe";

    /// <summary>Encrypted edition ID chosen by the user.</summary>
    public string EditionId { get; set; } = string.Empty;

    /// <summary>Billing cycle: "Monthly" | "Yearly" | "Lifetime".</summary>
    public string BillingCycle { get; set; } = string.Empty;

    /// <summary>ISO 4217 currency code (e.g. "USD", "EUR").</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Email address provided at checkout initiation.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string ContactEmail { get; set; } = string.Empty;

    /// <summary>Optional company name provided at checkout initiation.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string? CompanyName { get; set; }

    /// <summary>Session lifecycle state: "Pending" | "CheckoutCreated" | "Processing" | "RecoveryPending" | "Completed" | "Expired" | "Failed".</summary>
    public string Status { get; set; } = "Pending";

    /// <summary>UTC expiry timestamp — sessions not completed before this are marked Expired.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Set after successful tenant provisioning; null while still Pending.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string? TenantId { get; set; }

    /// <summary>Gateway payment intent/transaction ID populated from webhook payload on success.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string? StripePaymentIntentId { get; set; }
}
