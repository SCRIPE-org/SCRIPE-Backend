using Core.Application.Abstractions;

namespace Marketplace.Application;

/// <summary>
/// Registers all webhook event types emitted by the Marketplace module.
/// Covers app lifecycle events (published, unpublished, purchased, uninstalled),
/// submission workflow events (submitted, approved, rejected, revision_requested),
/// developer events (payout_processed, profile_verified),
/// and review moderation events (review_created, review_deleted).
/// </summary>
internal sealed class MarketplaceWebhookEventCatalog : IWebhookEventCatalog
{
    /// <summary>Registers all Marketplace events with the webhook event registry.</summary>
    public void Register(IWebhookEventRegistry registry)
    {
        // ── App Lifecycle ─────────────────────────────────────────────
        registry.Register(
            "marketplace.app_published",
            "Marketplace Apps",
            "App listing published to storefront"
        );
        registry.Register(
            "marketplace.app_unpublished",
            "Marketplace Apps",
            "App listing removed from storefront"
        );
        registry.Register(
            "marketplace.app_purchased",
            "Marketplace Apps",
            "Tenant purchased an app listing"
        );
        registry.Register(
            "marketplace.app_uninstalled",
            "Marketplace Apps",
            "Tenant uninstalled an app"
        );

        // ── Submission Workflow ───────────────────────────────────────
        registry.Register(
            "marketplace.submission_created",
            "Marketplace Submissions",
            "New app submission created for review"
        );
        registry.Register(
            "marketplace.submission_approved",
            "Marketplace Submissions",
            "App submission approved by reviewer"
        );
        registry.Register(
            "marketplace.submission_rejected",
            "Marketplace Submissions",
            "App submission rejected by reviewer"
        );
        registry.Register(
            "marketplace.submission_revision_requested",
            "Marketplace Submissions",
            "Revisions requested for app submission"
        );

        // ── Developer Events ─────────────────────────────────────────
        registry.Register(
            "marketplace.payout_processed",
            "Marketplace Financials",
            "Developer payout batch processed"
        );
        registry.Register(
            "marketplace.developer_verified",
            "Marketplace Developers",
            "Developer profile verified by platform admin"
        );

        // ── Reviews ──────────────────────────────────────────────────
        registry.Register(
            "marketplace.review_created",
            "Marketplace Reviews",
            "New app review submitted by tenant"
        );
        registry.Register(
            "marketplace.review_deleted",
            "Marketplace Reviews",
            "App review removed (moderated or by user)"
        );
    }
}
