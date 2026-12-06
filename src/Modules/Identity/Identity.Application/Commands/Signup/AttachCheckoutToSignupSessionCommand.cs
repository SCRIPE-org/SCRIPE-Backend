using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Host-dispatched after Entitlements creates the Stripe Checkout Session:
/// records the checkout session ID on the SignupSession (the correlation key the
/// activation webhook matches), snapshots the chosen plan, and transitions
/// Pending to AwaitingPayment. The signupRef itself never goes to Stripe.
/// </summary>
/// <param name="SignupRef">Signed opaque signup session reference.</param>
/// <param name="CheckoutSessionId">Stripe checkout session ID (cs_xxx).</param>
/// <param name="SubscriptionId">Encrypted Entitlements subscription ID (stored opaquely, no FK).</param>
/// <param name="BillingCycle">"monthly" | "yearly".</param>
/// <param name="Currency">"USD" | "EUR" | "SAR".</param>
public sealed record AttachCheckoutToSignupSessionCommand(
    string SignupRef,
    string CheckoutSessionId,
    string SubscriptionId,
    string? BillingCycle,
    string? Currency
) : ICommand, IInvalidatesCache, IIdempotentCommand,
    IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when checkout metadata attaches to a signup session.</summary>
    public string[] CachePrefixesToInvalidate => ["SignupSessions:"];
}
