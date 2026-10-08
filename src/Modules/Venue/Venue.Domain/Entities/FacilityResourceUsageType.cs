namespace Venue.Domain.Entities;

/// <summary>
/// One declared usage type for a <see cref="FacilityResourceProfile"/> (e.g. "football-5aside",
/// "birthday-party", "training-session"). Owned collection — no independent identity or
/// lifecycle outside its parent profile.
/// </summary>
// ARCH-EXEMPT: Owned collection value object without independent identity (NOT AuditableEntity)
/// <summary>
/// Represents the FacilityResourceUsageType type.
/// </summary>
public class FacilityResourceUsageType
{
    /// <summary>Stable short code, e.g. "football-5aside".</summary>
    public string Code { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
