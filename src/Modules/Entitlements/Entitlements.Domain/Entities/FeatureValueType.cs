namespace Entitlements.Domain.Entities;

/// <summary>How a feature's string value should be interpreted.</summary>
/// <summary>
/// Represents the FeatureValueType type.
/// </summary>
public enum FeatureValueType
{
    /// <summary>"true" / "false" â€” module/feature toggles.</summary>
    Boolean = 0,

    /// <summary>Integer value â€” quotas/limits. -1 means unlimited.</summary>
    Numeric = 1,

    /// <summary>Freeform string â€” config values like "csv", "pdf,csv,xlsx".</summary>
    Text = 2,
}
