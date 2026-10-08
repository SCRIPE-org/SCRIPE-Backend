namespace Core.Domain.Events;

/// <summary>
/// Raised by Entitlements.Application when a Stripe checkout.session.expired event
/// arrives for a self-service signup checkout (correlated by checkout session ID â€” R9).
///
/// Identity.Application handles this by marking the matching SignupSession Failed,
/// so the finalize page shows "Signup didn't complete. Your card was not charged."
/// The pending tenant itself is reclaimed later by the reaper job.
///
/// Cross-module boundary: published via IPublisher (in-process, monolith-only â€” R14/G15).
/// </summary>
/// <param name="CheckoutSessionId">The expired Stripe checkout.session ID.</param>
/// <summary>
/// Represents the SignupCheckoutExpiredEvent type.
/// </summary>
public sealed record SignupCheckoutExpiredEvent(
    string CheckoutSessionId
) : DomainEvent;
