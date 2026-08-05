using System.ComponentModel.DataAnnotations.Schema;

namespace Marketplace.Domain.Entities;

/// <summary>
/// Singleton — exactly ONE row, always.
/// Platform-wide default commission rate taken from marketplace developer payouts
/// (see <see cref="DeveloperPayout"/>).
///
/// Deliberately separate from Entitlements.PlatformCommission/ConnectPlatformSettings,
/// which is fenced ("do NOT add new features, migrate when Finance Phase 8 is ready")
/// and governs a different business relationship entirely: SCRIPE's cut of a TENANT's
/// own subscription revenue via Stripe Connect, not a cut of a marketplace developer's
/// app sale. Coupling the two would silently link unrelated pricing decisions.
///
/// Commission rate resolution chain (mirrors ConnectPlatformSettings' own documented
/// chain shape, applied to a different domain):
///   DeveloperProfile.CommissionRateOverride (per-developer, admin-negotiated)
///   → Marketplace.CommissionRatePercent edition feature (per-edition, e.g. a tier perk)
///   → MarketplaceCommissionSettings.GlobalCommissionRate (platform default, this entity)
///   → 0.20m hardcoded fallback (only if this singleton row is somehow missing)
///
/// Lives in the DB, not appsettings/env: this is a business/pricing parameter a platform
/// admin should be able to tune from the admin panel without a deploy, matching how
/// ConnectPlatformSettings' own analogous rate is stored and changed in this codebase.
/// </summary>
public class MarketplaceCommissionSettings : AuditableEntity<Guid>
{
    /// <summary>Well-known singleton ID — never changes.</summary>
    public static readonly Guid SingletonId = new("00000003-0000-0000-0000-000000000001");

    /// <summary>
    /// Platform-wide default commission rate (0.00-0.50 = 0%-50%).
    /// Applied when a developer's tenant has no per-edition or per-developer override.
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal GlobalCommissionRate { get; set; } = 0.20m;
}
