namespace Venue.Domain.Entities;

// ARCH-EXEMPT: Owned collection value object without independent identity (NOT AuditableEntity)
/// <summary>
/// One declared usage type for a <see cref="FacilityResourceProfile"/> (e.g. "football-5aside",
/// "birthday-contact", "training-session"). Owned collection — no independent identity or
/// lifecycle outside its parent profile.
/// </summary>
public class FacilityResourceUsageType
{
    /// <summary>Stable short code, e.g. "football-5aside".</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Human-readable display label for the usage type.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Optional canonical sport identifier from SportsCore.</summary>
    public Guid? SportId { get; set; }

    /// <summary>Optimistic concurrency row version token.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
