using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Records each time a promotion was redeemed during signup activation.
/// Used to enforce FirstTimeOnly promotions locally (R12) since Stripe's
/// first_time_transaction flag is meaningless for new-Customer-per-signup flows.
///
/// Written by the activation webhook (checkout.session.completed) when a
/// discount is present on the checkout session.
///
/// Retention: 12 months — rows purged by the entitlements-subscription-reconciliation
/// job extended to cover this table. Acknowledged trade-off: FirstTimeOnly enforcement
/// weakens past the 12-month horizon (accepted v1 per G4).
///
/// Note: hard-delete after 12 months (not soft-deleted — ephemeral compliance data).
/// </summary>
public class PromotionRedemption : Entity<Guid>
{
    // ── Foreign Keys ──

    /// <summary>The promotion that was redeemed.</summary>
    public Guid PromotionId { get; set; }

    /// <summary>The tenant that redeemed the promotion (set at activation time).</summary>
    public Guid TenantId { get; set; }

    // ── Hashed Identity ──

    /// <summary>
    /// SHA-256 hex-encoded lowercase hash of the subscriber's email address.
    /// Never store the raw email — this is a one-way lookup for FirstTimeOnly checks.
    /// Format: 64-character lowercase hex string.
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string EmailHash { get; set; } = string.Empty;

    // ── Timestamps ──

    /// <summary>UTC timestamp when the promotion was redeemed at checkout.</summary>
    public DateTime RedeemedAt { get; set; } = DateTime.UtcNow;

    // ── Navigation ──
    public virtual EditionPromotion Promotion { get; set; } = null!;
}
