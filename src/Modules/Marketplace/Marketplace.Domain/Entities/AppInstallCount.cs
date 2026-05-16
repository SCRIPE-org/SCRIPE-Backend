namespace Marketplace.Domain.Entities;

/// <summary>
/// Daily snapshot of installation metrics for an app listing.
/// Used by the analytics dashboard to display install trend charts
/// and calculate growth rates over time.
/// </summary>
public class AppInstallCount : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the app listing being tracked.</summary>
    public Guid AppListingId { get; set; }

    /// <summary>The date this snapshot represents (UTC, time component = 00:00:00).</summary>
    public DateTime Date { get; set; }

    /// <summary>Net new installs on this date (installs minus uninstalls).</summary>
    public int NetInstalls { get; set; }

    /// <summary>Total number of active installations as of end-of-day.</summary>
    public int TotalActiveInstalls { get; set; }

    // ── Navigation Properties ──

    /// <summary>The app listing this metric belongs to.</summary>
    public virtual AppListing AppListing { get; set; } = default!;
}
