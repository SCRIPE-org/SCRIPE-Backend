namespace Plugins.Domain.Events;

/// <summary>Raised when a plugin is installed in a tenant.</summary>
/// <param name="InstallationId">The plugin installation record ID.</param>
/// <param name="PluginDefinitionId">The installed plugin definition ID.</param>
/// <param name="TenantId">The tenant that installed the plugin.</param>
/// <summary>
/// Represents the PluginInstalledEvent type.
/// </summary>
public record PluginInstalledEvent(Guid InstallationId, Guid PluginDefinitionId, Guid TenantId)
    : DomainEvent;

/// <summary>Raised when a plugin is uninstalled from a tenant.</summary>
/// <param name="InstallationId">The plugin installation record ID.</param>
/// <param name="PluginDefinitionId">The uninstalled plugin definition ID.</param>
/// <param name="TenantId">The tenant that removed the plugin.</param>
/// <summary>
/// Represents the PluginUninstalledEvent type.
/// </summary>
public record PluginUninstalledEvent(Guid InstallationId, Guid PluginDefinitionId, Guid TenantId)
    : DomainEvent;

/// <summary>Raised when a plugin installation transitions to Active status.</summary>
/// <param name="InstallationId">The plugin installation record ID.</param>
/// <param name="TenantId">The tenant where the plugin was activated.</param>
/// <summary>
/// Represents the PluginActivatedEvent type.
/// </summary>
public record PluginActivatedEvent(Guid InstallationId, Guid TenantId) : DomainEvent;

/// <summary>Raised when a plugin installation is disabled by an admin.</summary>
/// <param name="InstallationId">The plugin installation record ID.</param>
/// <param name="TenantId">The tenant where the plugin was deactivated.</param>
/// <summary>
/// Represents the PluginDeactivatedEvent type.
/// </summary>
public record PluginDeactivatedEvent(Guid InstallationId, Guid TenantId) : DomainEvent;

/// <summary>Raised when a plugin installation is upgraded to a new version.</summary>
/// <param name="InstallationId">The plugin installation record ID.</param>
/// <param name="TenantId">The tenant where the upgrade occurred.</param>
/// <param name="OldVersionId">The previous plugin version ID.</param>
/// <param name="NewVersionId">The newly applied plugin version ID.</param>
/// <summary>
/// Represents the PluginVersionUpgradedEvent type.
/// </summary>
public record PluginVersionUpgradedEvent(
    Guid InstallationId,
    Guid TenantId,
    Guid OldVersionId,
    Guid NewVersionId
) : DomainEvent;
