using Core.Domain.Abstractions;

namespace Marketplace.Domain.Entities;

/// <summary>
/// Records a purchase transaction when a tenant buys/installs a paid app.
/// Tracks the amount paid, currency, and transaction status for financial reporting
/// and payout calculations.
/// </summary>
public class AppPurchase : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Foreign key to the purchased app listing.</summary>
    public Guid AppListingId { get; set; }

    /// <summary>Tenant that made the purchase.</summary>
    public Guid TenantId { get; set; }

    Guid? ITenantAwareEntity.TenantId
    {
        get => TenantId;
        set =>
            TenantId =
                value is { } tenantId && tenantId != Guid.Empty
                    ? tenantId
                    : throw new ArgumentException(
                        "AppPurchase TenantId must be a non-empty GUID.",
                        nameof(value)
                    );
    }

    /// <summary>UTC date and time when the purchase was completed.</summary>
    public DateTime PurchaseDate { get; set; }

    /// <summary>Total amount charged (after any discounts or trials).</summary>
    public decimal AmountPaid { get; set; }

    /// <summary>ISO 4217 currency code (e.g., "USD", "EUR").</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>Payment status (e.g., "Completed", "Refunded", "Pending").</summary>
    public string Status { get; set; } = string.Empty;

    // ── Navigation Properties ──

    /// <summary>The app listing that was purchased.</summary>
    public virtual AppListing AppListing { get; set; } = default!;
}
