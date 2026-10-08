namespace Core.Domain.Events;

/// <summary>
/// Raised by Entitlements.Application when a Stripe checkout.session.completed event
/// activates a PendingPayment subscription that was created by the self-service signup saga.
///
/// Identity.Application handles this event by locating the SignupSession whose
/// ActiveCheckoutSessionId matches <see cref="CheckoutSessionId"/> and transitioning it
/// AwaitingPayment â†’ Active. The signupRef itself is NEVER sent to or read from Stripe (R9);
/// the checkout session ID is the sole correlation key across the module boundary.
///
/// The frontend finalize page then polls GET /signup/status until "active" and calls
/// POST /signup/complete-session, which atomically consumes the ref (Active â†’ Consumed)
/// and issues JWTs â€” consumption happens there, not here.
///
/// Cross-module boundary: published via IPublisher (in-process, monolith-only â€” R14/G15).
/// Entitlements raises it; Identity handles it. No direct module-to-module reference.
/// </summary>
/// <param name="TenantId">The tenant ID from SCRIPE's local subscription record.</param>
/// <param name="CheckoutSessionId">The Stripe checkout.session ID â€” correlation key to SignupSession.ActiveCheckoutSessionId.</param>
/// <param name="StripeSubscriptionId">The Stripe subscription ID (audit trail).</param>
/// <param name="StripeCustomerId">The Stripe customer ID (audit trail).</param>
/// <param name="IsTrialing">True when the Stripe subscription started in a trial period.</param>
/// <param name="TrialEndsAt">UTC end of the trial (drives "free until {date}" email copy).</param>
/// <summary>
/// Represents the SignupCheckoutCompletedEvent type.
/// </summary>
public sealed record SignupCheckoutCompletedEvent(
    Guid TenantId,
    string CheckoutSessionId,
    string? StripeSubscriptionId,
    string? StripeCustomerId,
    bool IsTrialing,
    DateTime? TrialEndsAt
) : DomainEvent;
