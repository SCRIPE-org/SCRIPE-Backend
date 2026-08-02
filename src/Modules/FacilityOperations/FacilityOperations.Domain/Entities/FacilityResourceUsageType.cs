namespace FacilityOperations.Domain.Entities;

/// <summary>
/// One declared usage type for a <see cref="FacilityResourceProfile"/> (e.g. "football-5aside",
/// "birthday-party", "training-session"). Owned collection — no independent identity or
/// lifecycle outside its parent profile.
/// </summary>
public class FacilityResourceUsageType
{
    /// <summary>Stable short code, e.g. "football-5aside".</summary>
    public string Code { get; set; } = null!;

    public string Label { get; set; } = null!;
}
