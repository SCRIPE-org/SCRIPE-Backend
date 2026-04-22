using Core.Application.Abstractions;

namespace Entitlements.Application;

/// <summary>
/// Declares all webhook event types owned by the Entitlements module.
/// Implements <see cref="IWebhookEventCatalog"/> for auto-discovery at startup.
///
/// Each event key follows the pattern: "{entity}.{action}"
/// Categories group events in the webhook subscription UI.
/// </summary>
internal sealed class EntitlementsWebhookEventCatalog : IWebhookEventCatalog
{
    public void Register(IWebhookEventRegistry registry)
    {
        // ─── Subscription Lifecycle ────────────────────────────────
        registry.Register("subscription.created", "Billing", "New subscription created");
        registry.Register("subscription.activated", "Billing", "Subscription activated");
        registry.Register("subscription.cancelled", "Billing", "Subscription cancelled");
        registry.Register("subscription.expired", "Billing", "Subscription expired");
        registry.Register("subscription.renewed", "Billing", "Subscription renewed");
        registry.Register("subscription.upgraded", "Billing", "Subscription plan upgraded");
        registry.Register("subscription.downgraded", "Billing", "Subscription plan downgraded");
        registry.Register("subscription.trial_ending", "Billing", "Trial period ending soon");

        // ─── Invoice Lifecycle ─────────────────────────────────────
        registry.Register("invoice.created", "Billing", "New invoice generated");
        registry.Register("invoice.paid", "Billing", "Invoice payment received");
        registry.Register("invoice.overdue", "Billing", "Invoice past due date");
        registry.Register("invoice.voided", "Billing", "Invoice voided");

        // ─── Payment & Refund ──────────────────────────────────────
        registry.Register("payment.succeeded", "Billing", "Payment processed successfully");
        registry.Register("payment.failed", "Billing", "Payment processing failed");
        registry.Register("refund.created", "Billing", "Refund initiated");
    }
}
