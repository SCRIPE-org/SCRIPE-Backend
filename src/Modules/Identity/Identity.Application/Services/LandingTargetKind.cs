namespace Identity.Application.Services;

/// <summary>
/// Discriminator for structured administrator startup landing target tokens.
/// </summary>
public enum LandingTargetKind
{
    /// <summary>Defers startup resolution to the next precedence tier.</summary>
    Default = 0,

    /// <summary>Resolves to the Platform or Tenant Overview route (<c>/overview</c>).</summary>
    Overview = 1,

    /// <summary>Resolves to the Operational Personal Home (<c>/hub</c>).</summary>
    Hub = 2,

    /// <summary>Resolves to a specific workspace's context-aware effective home route.</summary>
    Workspace = 3,

    /// <summary>Resolves to a specific leaf menu item's route by stable slug.</summary>
    MenuItem = 4,
}
