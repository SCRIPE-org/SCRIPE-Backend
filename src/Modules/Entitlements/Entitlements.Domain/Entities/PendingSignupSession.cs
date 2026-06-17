namespace Entitlements.Domain.Entities;

/// <summary>
/// Bridges the signup plans page → Stripe checkout → tenant provisioning.
/// Created when a prospective customer starts a checkout session, updated when
/// the webhook confirms payment and tenant provisioning completes.
/// </summary>
public class PendingSignupSession : AuditableEntity<Guid>
{
    /// <summary>Stripe Checkout session ID (e.g. "cs_test_...").</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Encrypted edition ID chosen by the user.</summary>
    public string EditionId { get; set; } = string.Empty;

    /// <summary>Billing cycle: "Monthly" | "Yearly" | "Lifetime".</summary>
    public string BillingCycle { get; set; } = string.Empty;

    /// <summary>ISO 4217 currency code (e.g. "USD", "EUR").</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>Email address provided at checkout initiation.</summary>
    public string ContactEmail { get; set; } = string.Empty;

    /// <summary>Optional company name provided at checkout initiation.</summary>
    public string? CompanyName { get; set; }

    /// <summary>Session lifecycle state: "Pending" | "CheckoutCreated" | "Processing" | "RecoveryPending" | "Completed" | "Expired" | "Failed".</summary>
    public string Status { get; set; } = "Pending";

    /// <summary>UTC expiry timestamp — sessions not completed before this are marked Expired.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Set after successful tenant provisioning; null while still Pending.</summary>
    public string? TenantId { get; set; }

    /// <summary>Stripe PaymentIntent ID — populated from the webhook payload on success.</summary>
    public string? StripePaymentIntentId { get; set; }
}
