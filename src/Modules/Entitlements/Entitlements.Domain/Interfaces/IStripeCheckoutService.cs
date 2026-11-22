namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Abstraction over the Stripe Checkout API for creating platform-level signup sessions.
/// Decouples the application layer from the Stripe.net SDK.
/// </summary>
public interface IStripeCheckoutService
{
    /// <summary>
    /// Create a Stripe Checkout session for a prospective customer signing up for a SCRIPE edition.
    /// </summary>
    /// <param name="editionId">The encrypted edition ID (stored in metadata for webhook reconciliation).</param>
    /// <param name="billingCycle">"Monthly", "Yearly", or "Lifetime".</param>
    /// <param name="currency">ISO 4217 currency code, e.g. "USD".</param>
    /// <param name="amount">Gross amount in major currency units (e.g. 99.00 for $99).</param>
    /// <param name="contactEmail">Pre-fills the Stripe Checkout form.</param>
    /// <param name="companyName">Optional company name included in the line-item description.</param>
    /// <param name="successUrl">Redirect URL on successful payment.</param>
    /// <param name="cancelUrl">Redirect URL when the user abandons checkout.</param>
    /// <param name="pendingSessionId">Our internal PendingSignupSession ID, stored in Stripe metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A <see cref="StripeCheckoutResult"/> containing the Stripe session ID and hosted checkout URL.</returns>
    Task<StripeCheckoutResult> CreateCheckoutSessionAsync(
        string editionId,
        string billingCycle,
        string currency,
        decimal amount,
        string contactEmail,
        string? companyName,
        string successUrl,
        string cancelUrl,
        string pendingSessionId,
        CancellationToken ct = default
    );
}

/// <summary>Result returned by <see cref="IStripeCheckoutService.CreateCheckoutSessionAsync"/>.</summary>
/// <summary>
/// Represents the StripeCheckoutResult type.
/// </summary>
public record StripeCheckoutResult(string SessionId, string CheckoutUrl);
