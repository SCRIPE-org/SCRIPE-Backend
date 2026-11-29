namespace Plugins.Domain.Enums;

/// <summary>
/// Lifecycle status of a plugin installation within a tenant.
/// </summary>
public enum InstallationStatus
{
    /// <summary>Plugin is currently being provisioned and configured.</summary>
    Installing = 1,

    /// <summary>Plugin is fully installed and operational.</summary>
    Active = 2,

    /// <summary>Plugin is installed but temporarily disabled by an admin.</summary>
    Disabled = 3,

    /// <summary>Plugin is being removed and its data is being cleaned up.</summary>
    Uninstalling = 4,

    /// <summary>Installation failed during provisioning or health check.</summary>
    Failed = 5,
}
