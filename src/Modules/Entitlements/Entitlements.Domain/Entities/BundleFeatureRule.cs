using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Maps a feature toggle to a specific value within a <see cref="Bundle"/>.
/// When the bundle is expanded during provisioning, these feature values
/// are applied as overrides for the tenant.
/// </summary>
public class BundleFeatureRule : Entity<Guid>
{
    public Guid BundleId { get; set; }

    /// <summary>Feature name, e.g. "Identity.Impersonation.Enabled".</summary>
    [Required]
    [MaxLength(200)]
    public string FeatureName { get; set; } = null!;

    /// <summary>Feature value to apply, e.g. "true", "false", "50".</summary>
    [Required]
    [MaxLength(500)]
    public string Value { get; set; } = null!;

    // ── Navigation ──
    public Bundle Bundle { get; set; } = null!;
}
