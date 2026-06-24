using Marketplace.Domain.Enums;

namespace Marketplace.Domain.Entities;

/// <summary>
/// Domain entity class representing a App Pricing record.
/// Inherits from AuditableEntity to track audit logs (CreatedAt, CreatedBy, UpdatedAt, UpdatedBy, IsDeleted) and optimistic concurrency fields.
/// </summary>
public class AppPricing : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the app listing this pricing belongs to.</summary>
    public Guid AppListingId { get; set; }

    /// <summary>The pricing model (Free, PaidOnce, Subscription, Freemium, PerSeat, UsageBased).</summary>
    public PricingModel Model { get; set; }

    /// <summary>Base price in the specified currency (0 for free apps).</summary>
    public decimal Price { get; set; }

    /// <summary>ISO 4217 currency code for the price (e.g., "USD").</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>Number of trial days before payment is required (0 = no trial).</summary>
    public int TrialDays { get; set; }

    // ── Navigation Properties ──

    /// <summary>The app listing this pricing configuration belongs to.</summary>
    public virtual AppListing AppListing { get; set; } = default!;
}
