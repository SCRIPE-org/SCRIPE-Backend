namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Reset the current draft branding to a known baseline.
/// </summary>
public enum ResetType
{
    /// <summary>Revert draft to the currently published (live) branding.</summary>
    Published = 0,

    /// <summary>Revert draft to the system global defaults (tenant admin only).</summary>
    GlobalDefault = 1,

    /// <summary>Revert draft to the factory-shipped SCRIPE Default theme (system admin only).</summary>
    FactoryDefault = 2,
}
