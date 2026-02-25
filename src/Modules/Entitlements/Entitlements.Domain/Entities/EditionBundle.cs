namespace Entitlements.Domain.Entities;

/// <summary>
/// Junction table binding an Edition to a Bundle.
/// When a tenant subscribes to this Edition, all attached Bundles are expanded
/// to materialize permission grants/denies and feature overrides.
/// </summary>
public class EditionBundle : Entity<Guid>
{
    public Guid EditionId { get; set; }
    public Guid BundleId { get; set; }

    // ── Navigation ──
    public Edition Edition { get; set; } = null!;
    public Bundle Bundle { get; set; } = null!;
}
