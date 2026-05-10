namespace Plugins.Domain.Events;

public record PluginInstalledEvent(Guid InstallationId, Guid PluginDefinitionId, Guid TenantId) : DomainEvent;
public record PluginUninstalledEvent(Guid InstallationId, Guid PluginDefinitionId, Guid TenantId) : DomainEvent;
public record PluginActivatedEvent(Guid InstallationId, Guid TenantId) : DomainEvent;
public record PluginDeactivatedEvent(Guid InstallationId, Guid TenantId) : DomainEvent;
public record PluginVersionUpgradedEvent(Guid InstallationId, Guid TenantId, Guid OldVersionId, Guid NewVersionId) : DomainEvent;
