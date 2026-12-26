using Core.Domain.Abstractions;

namespace Marketplace.Domain.Entities;

/// <summary>
/// Represents a developer (tenant) registered to publish apps on the marketplace.
/// Each tenant can have at most one developer profile. Verification is performed
/// by platform admins before the developer can publish paid apps.
/// </summary>
public class DeveloperProfile : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>The tenant that owns this developer profile.</summary>
    public Guid TenantId { get; set; }

    Guid? ITenantAwareEntity.TenantId
    {
        get => TenantId;
        set =>
            TenantId =
                value is { } tenantId && tenantId != Guid.Empty
                    ? tenantId
                    : throw new ArgumentException(
                        "DeveloperProfile TenantId must be a non-empty GUID.",
                        nameof(value)
                    );
    }

    /// <summary>Public display name of the developer/organization.</summary>
    public string DeveloperName { get; set; } = string.Empty;

    /// <summary>Developer's website URL for branding and verification.</summary>
    public string Website { get; set; } = string.Empty;

    /// <summary>Email address for support inquiries from app users.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string SupportEmail { get; set; } = string.Empty;

    /// <summary>Developer biography/description shown on the developer page.</summary>
    public string Bio { get; set; } = string.Empty;

    /// <summary>Whether the developer has been verified by platform admins.</summary>
    public bool IsVerified { get; set; }

    /// <summary>Stripe Connect account ID for receiving marketplace payouts.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string StripeConnectAccountId { get; set; } = string.Empty;

    /// <summary>
    /// Per-developer commission rate override (0.00-1.00), for an individually-negotiated
    /// deal. Null = use the edition-level or platform-global default rate. See
    /// <see cref="MarketplaceCommissionSettings"/> for the full resolution chain.
    /// </summary>
    public decimal? CommissionRateOverride { get; set; }

    // ── Navigation Properties ──

    /// <summary>All app listings published by this developer.</summary>
    public virtual ICollection<AppListing> AppListings { get; set; } = new List<AppListing>();

    /// <summary>Payout history for revenue sharing settlements.</summary>
    public virtual ICollection<DeveloperPayout> Payouts { get; set; } = new List<DeveloperPayout>();
}
