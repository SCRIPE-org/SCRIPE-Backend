using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Core.Domain.Enums;

namespace Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;

/// <summary>
/// Phase 2 of the self-service signup saga (Entitlements side, Host-orchestrated).
///
/// FREE editions     → delegates to the core AssignEdition path (subscription Active immediately,
///                     permission sync fires).
/// TRIAL/PAID        → creates a PendingPayment subscription + a Stripe Checkout Session
///                     (mode=subscription, pre-synced StripePriceId, allow_promotion_codes=true,
///                     trial_period_days for trials) and returns the hosted checkout URL.
///                     NOTHING activates until the webhook confirms (R1) — trials collect a card.
/// CONTACT-SALES     → rejected; leads go through POST /signup/contact-sales.
///
/// Does NOT implement IRequireFeature — the tenant has no subscription yet (chicken-and-egg).
/// The signupRef is NEVER part of this command or the Stripe metadata (R9); the Host attaches
/// the returned CheckoutSessionId to the SignupSession for webhook correlation.
/// </summary>
public sealed record AssignEditionSelfServiceCommand(
    string TenantId,
    string EditionId,
    Currency Currency = Currency.USD,
    /// <summary>"monthly" | "yearly" — post-trial billing cycle chosen in the wizard.</summary>
    string? BillingCycle = "monthly",
    /// <summary>"free" | "trial" | "checkout" — resolved server-side by the Host controller.</summary>
    string? CheckoutMode = "free",
    /// <summary>Signup email — becomes the Stripe customer email on the hosted page.</summary>
    string? CustomerEmail = null
) : ICommand<SelfServiceAssignResult>, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.created";
}

/// <summary>
/// Result of the self-service edition assignment.
/// Free mode: only SubscriptionId is set. Trial/paid: checkout fields are populated and the
/// Host must (a) attach CheckoutSessionId to the SignupSession and (b) return CheckoutUrl
/// to the frontend for redirect.
/// </summary>
public sealed record SelfServiceAssignResult(
    /// <summary>Encrypted TenantSubscription ID.</summary>
    string SubscriptionId,
    /// <summary>Stripe-hosted checkout URL (null for free editions).</summary>
    string? CheckoutUrl,
    /// <summary>Stripe checkout session ID — the R9-compliant correlation key (null for free).</summary>
    string? CheckoutSessionId,
    /// <summary>UTC expiry of the hosted checkout session (frontend countdown).</summary>
    DateTime? CheckoutExpiresAt
);
