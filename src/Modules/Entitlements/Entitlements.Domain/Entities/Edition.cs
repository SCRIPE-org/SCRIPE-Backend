using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A named plan that bundles feature values (e.g. "Basic", "Pro", "Enterprise Reseller").
/// System editions are created by NEXORA admins. Retail editions are created by reseller tenants.
/// </summary>
public class Edition : AuditableEntity<Guid>
{
    /// <summary>Internal unique name, e.g. "basic", "pro", "enterprise-reseller".</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>Display name in English.</summary>
    [MaxLength(300)]
    public string? DisplayNameEn { get; set; }

    /// <summary>Display name in Arabic.</summary>
    [MaxLength(300)]
    public string? DisplayNameAr { get; set; }

    /// <summary>Optional description of this edition.</summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>True if created by the platform (not a reseller).</summary>
    public bool IsSystem { get; set; }

    /// <summary>True if this edition is retired (no new assignments allowed).</summary>
    public bool IsRetired { get; set; }

    /// <summary>
    /// Null = system edition. Non-null = retail edition created by this tenant (reseller).
    /// </summary>
    public Guid? CreatedByTenantId { get; set; }

    /// <summary>
    /// Edition to auto-downgrade to when subscription expires (e.g. Pro → Free).
    /// Null = suspend tenant on expiry instead of downgrading.
    /// </summary>
    public Guid? FallbackEditionId { get; set; }

    /// <summary>
    /// What happens when a tenant downgrades to this edition and their resources
    /// exceed the new limits. Default = Block (reject the change).
    /// </summary>
    public OverflowPolicy OverflowPolicy { get; set; } = OverflowPolicy.Block;

    /// <summary>Current published version number. Starts at 1.</summary>
    public int CurrentVersion { get; set; } = 1;

    // ── Navigation ──
    public Edition? FallbackEdition { get; set; }
    public ICollection<EditionFeature> Features { get; set; } = new List<EditionFeature>();
    public ICollection<EditionPrice> Prices { get; set; } = new List<EditionPrice>();
    public ICollection<TenantSubscription> Subscriptions { get; set; } =
        new List<TenantSubscription>();
    public ICollection<EditionVersion> Versions { get; set; } = new List<EditionVersion>();
}
