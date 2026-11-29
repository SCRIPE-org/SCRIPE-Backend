using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Records a theme purchase by a tenant (for StandaloneOnly or buyable EditionGated themes).
/// v1: System admin manually grants purchases (TransactionRef = "manual-grant").
/// v2: Stripe integration creates records via webhook (TransactionRef = PaymentIntent ID).
/// </summary>
public class LoginThemePurchase : AuditableEntity<Guid>
{
    /// <summary>The tenant that purchased the theme.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The theme that was purchased.</summary>
    public Guid LoginThemeId { get; set; }

    /// <summary>Navigation property to the purchased login theme.</summary>
    public virtual LoginTheme LoginTheme { get; set; } = default!;

    /// <summary>The admin who initiated the purchase.</summary>
    public Guid PurchasedByAdminId { get; set; }

    /// <summary>Amount paid at time of purchase (locked — unaffected by future price changes).</summary>
    public decimal PaidAmount { get; set; }

    /// <summary>Currency code (e.g., "USD").</summary>
    [MaxLength(3)]
    public string Currency { get; set; } = "USD";

    /// <summary>
    /// External payment reference (e.g., Stripe PaymentIntent ID).
    /// "manual-grant" for admin-granted purchases in v1.
    /// </summary>
    [MaxLength(200)]
    public string? TransactionRef { get; set; }

    /// <summary>When the purchase was made.</summary>
    public DateTime PurchasedAt { get; set; }

    /// <summary>Whether this purchase has been refunded.</summary>
    public bool IsRefunded { get; set; }

    /// <summary>When the refund was issued (null if not refunded).</summary>
    public DateTime? RefundedAt { get; set; }
}
