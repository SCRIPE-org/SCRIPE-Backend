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

        // ─── Stripe Connect & Commissions ──────────────────────────
        registry.Register(
            "stripe_account.connected",
            "Stripe Connect",
            "Tenant connected their Stripe account"
        );
        registry.Register(
            "stripe_account.disconnected",
            "Stripe Connect",
            "Tenant disconnected their Stripe account"
        );
        registry.Register("commission.recorded", "Stripe Connect", "Platform commission recorded");
        registry.Register("payout.created", "Stripe Connect", "Payout to tenant created");
        registry.Register("payout.paid", "Stripe Connect", "Payout to tenant successful");
        registry.Register("payout.failed", "Stripe Connect", "Payout to tenant failed");

        // ─── Tier 2 Customer Account Subscriptions ─────────────────────────────
        registry.Register(
            "customer_account_subscription.created",
            "Customer Account Subscriptions",
            "End-customer account subscription created"
        );
        registry.Register(
            "customer_account_subscription.renewed",
            "Customer Account Subscriptions",
            "End-customer account subscription renewed"
        );
        registry.Register(
            "customer_account_subscription.cancelled",
            "Customer Account Subscriptions",
            "End-customer account subscription cancelled"
        );
        registry.Register(
            "customer_account_subscription.expired",
            "Customer Account Subscriptions",
            "End-customer account subscription expired"
        );
        registry.Register(
            "customer_account_subscription.plan_changed",
            "Customer Account Subscriptions",
            "End-user switched to different plan"
        );

        // ─── Plans & Features ──────────────────────────────────────
        registry.Register("edition.created", "Editions", "New edition/plan created");
        registry.Register("edition.updated", "Editions", "Edition/plan details updated");
        registry.Register("edition.deleted", "Editions", "Edition/plan soft-deleted");
        registry.Register(
            "edition.feature_changed",
            "Editions",
            "Edition feature value added or updated"
        );
        registry.Register("edition.feature_removed", "Editions", "Edition feature value removed");
        registry.Register("promotion.created", "Promotions", "New promotion/discount created");
        registry.Register("promotion.applied", "Promotions", "Promotion applied to subscription");
        registry.Register(
            "tenant_feature.overridden",
            "Features",
            "Tenant feature limits overridden"
        );
        registry.Register(
            "tenant_feature.override_removed",
            "Features",
            "Tenant feature override removed"
        );

        // ─── Subscription Extended Events ─────────────────────────
        registry.Register(
            "subscription.trial_converted",
            "Billing",
            "Trial subscription converted to paid"
        );
        registry.Register("subscription.revoked", "Billing", "Subscription forcibly revoked");
        registry.Register(
            "subscription.currency_changed",
            "Billing",
            "Subscription billing currency changed"
        );

        // ─── Feature Definitions ───────────────────────────────────
        registry.Register("feature.created", "Features", "Feature definition created");
        registry.Register("feature.updated", "Features", "Feature definition updated");
        registry.Register("feature.deleted", "Features", "Feature definition deleted");

        // ─── Promotion Lifecycle ───────────────────────────────────
        registry.Register("promotion.updated", "Promotions", "Promotion settings updated");
        registry.Register("promotion.deleted", "Promotions", "Promotion soft-deleted");

        // ─── Tenant Plan Lifecycle (Tier 2) ────────────────────────
        registry.Register("tenant_plan.created", "Tenant Plans", "Tenant plan created");
        registry.Register("tenant_plan.updated", "Tenant Plans", "Tenant plan updated");
        registry.Register("tenant_plan.deleted", "Tenant Plans", "Tenant plan soft-deleted");
        registry.Register("tenant_plan.published", "Tenant Plans", "Tenant plan version published");
        registry.Register("tenant_plan.archived", "Tenant Plans", "Tenant plan archived");

        // ─── Edition Versioning ────────────────────────────────────
        registry.Register("edition_version.created", "Editions", "Edition version draft created");
        registry.Register(
            "edition_version.published",
            "Editions",
            "Edition version published and rolled out"
        );

        // ─── Pricing ──────────────────────────────────────────────
        registry.Register("edition.pricing_changed", "Editions", "Edition pricing tiers updated");
    }
}
