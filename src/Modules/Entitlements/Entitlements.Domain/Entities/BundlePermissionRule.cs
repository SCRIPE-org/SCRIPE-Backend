using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Maps a permission code to a grant or deny action within a <see cref="Bundle"/>.
/// Uses permission codes (strings) instead of IDs to avoid cross-module FK dependencies.
/// Identity resolves codes to Permission IDs at sync time.
/// </summary>
public class BundlePermissionRule : Entity<Guid>
{
    public Guid BundleId { get; set; }

    /// <summary>
    /// Permission code pattern, e.g. "admins.view", "admins.*" (wildcard).
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string PermissionCode { get; set; } = null!;

    /// <summary>"grant" or "deny". Deny always trumps grant when bundles conflict.</summary>
    [Required]
    [MaxLength(10)]
    public string Mode { get; set; } = "grant";

    // ── Navigation ──
    public Bundle Bundle { get; set; } = null!;
}
