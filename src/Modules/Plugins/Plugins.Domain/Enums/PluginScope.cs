namespace Plugins.Domain.Enums;

/// <summary>
/// Defines the visibility and access scope of a plugin definition.
/// </summary>
public enum PluginScope
{
    /// <summary>Plugin is scoped to individual tenants; each tenant installs separately.</summary>
    Tenant = 1,
    /// <summary>Plugin is globally available and applies platform-wide.</summary>
    Global = 2
}
