namespace Plugins.Domain.Enums;

/// <summary>
/// Defines utility methods and parameters for the Plugin Scope component within the identity, billing, or system layers.
/// </summary>
public enum PluginScope
{
    /// <summary>Plugin is scoped to individual tenants; each tenant installs separately.</summary>
    Tenant = 1,

    /// <summary>Plugin is globally available and applies platform-wide.</summary>
    Global = 2,
}
