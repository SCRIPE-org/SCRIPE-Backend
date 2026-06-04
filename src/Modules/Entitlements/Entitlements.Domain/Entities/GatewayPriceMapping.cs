using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Caches the mapping between an EditionPrice and a gateway-specific product/plan ID.
/// Prevents PayPal (and future gateways) from creating duplicate Products and Plans
/// on every checkout call, which exhausts API rate limits and pollutes the gateway account.
///
/// Resolution logic in PayPalPaymentGateway:
///   1. Check GatewayPriceMapping for (EditionPriceId, Gateway=PayPal, IsActive=true)
///   2. If found → use cached GatewayProductId + GatewayPlanId
///   3. If not found → create Product + Plan via API → insert mapping
/// </summary>
public class GatewayPriceMapping : AuditableEntity<Guid>
{
    // ── References ───────────────────────────────────────────────────────────────

    /// <summary>The EditionPrice this mapping is for.</summary>
    public Guid EditionPriceId { get; set; }

    /// <summary>Which payment gateway this mapping applies to.</summary>
    public PaymentGatewayType Gateway { get; set; }

    // ── Gateway IDs ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Gateway-specific product ID.
    /// PayPal: PROD-xxx
    /// Paymob: item_id (if applicable)
    /// </summary>
    [MaxLength(255)]
    public string GatewayProductId { get; set; } = string.Empty;

    /// <summary>
    /// Gateway-specific plan/price ID.
    /// PayPal: P-xxx (Billing Plan ID)
    /// </summary>
    [MaxLength(255)]
    public string GatewayPlanId { get; set; } = string.Empty;

    /// <summary>
    /// Additional gateway-specific reference (e.g. PayPal product name stored for debugging).
    /// </summary>
    [MaxLength(255)]
    public string? GatewayMetadata { get; set; }

    // ── Validity ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Whether this mapping is still active.
    /// Set to false when EditionPrice is deactivated or gateway plan is archived.
    /// </summary>
    public new bool IsActive { get; set; } = true;

    /// <summary>
    /// When this mapping was last verified against the gateway API.
    /// Stale mappings (> 30 days) are re-verified before use.
    /// </summary>
    public DateTime? LastVerifiedAt { get; set; }

    // ── Navigation ────────────────────────────────────────────────────────────────

    /// <summary>The EditionPrice this mapping belongs to.</summary>
    public virtual EditionPrice EditionPrice { get; set; } = default!;
}
