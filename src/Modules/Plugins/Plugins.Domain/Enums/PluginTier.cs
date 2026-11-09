namespace Plugins.Domain.Enums;

/// <summary>
/// Defines utility methods and parameters for the Plugin Tier component within the identity, billing, or system layers.
/// </summary>
public enum PluginTier
{
    /// <summary>Tier 1: Embedded plugin loaded as a .NET assembly within the host process.</summary>
    Tier1 = 1,

    /// <summary>Tier 2: External plugin running as a standalone HTTP service.</summary>
    Tier2 = 2,
}
