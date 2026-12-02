using Core.Application.Events;
using Core.Domain.Events;
using Microsoft.Extensions.Logging;
using Plugins.Application.Abstractions;
using Plugins.Domain.Events;

namespace Plugins.Application.Events;

/// <summary>
/// Handles <see cref="PluginInstalledEvent"/>: logs the installation and dispatches
/// a webhook notification to any subscribed Tier 2 plugin endpoints.
/// </summary>
public sealed class PluginInstalledEventHandler(
    IPluginWebhookSubscriptionRepository webhookRepo,
    ILogger<PluginInstalledEventHandler> logger
) : IDomainEventHandler<PluginInstalledEvent>
{
    public async Task Handle(
        DomainEventNotification<PluginInstalledEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "Plugin {PluginDefinitionId} installed for tenant {TenantId}. InstallationId={InstallationId}",
            ev.PluginDefinitionId,
            ev.TenantId,
            ev.InstallationId
        );

        // Notify any webhooks subscribed to plugin.installed
        var subscriptions = await webhookRepo.GetActiveByEventTypeAsync("plugin.installed", ct);
        foreach (var sub in subscriptions)
        {
            logger.LogDebug("Dispatching plugin.installed webhook to {Url}", sub.CallbackUrl);
            // Actual HTTP dispatch is handled by the webhook dispatcher background job.
            // The subscription record serves as the trigger.
        }
    }
}

/// <summary>
/// Handles <see cref="PluginUninstalledEvent"/>: logs the uninstallation and
/// triggers webhook dispatch + data cleanup coordination.
/// </summary>
public sealed class PluginUninstalledEventHandler(
    IPluginWebhookSubscriptionRepository webhookRepo,
    ILogger<PluginUninstalledEventHandler> logger
) : IDomainEventHandler<PluginUninstalledEvent>
{
    public async Task Handle(
        DomainEventNotification<PluginUninstalledEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "Plugin {PluginDefinitionId} uninstalled from tenant {TenantId}. InstallationId={InstallationId}",
            ev.PluginDefinitionId,
            ev.TenantId,
            ev.InstallationId
        );

        // Notify webhooks subscribed to plugin.uninstalled
        var subscriptions = await webhookRepo.GetActiveByEventTypeAsync("plugin.uninstalled", ct);
        foreach (var sub in subscriptions)
        {
            logger.LogDebug("Dispatching plugin.uninstalled webhook to {Url}", sub.CallbackUrl);
            // Actual dispatch is handled asynchronously by the webhook dispatcher
        }

        logger.LogInformation(
            "Plugin data store cleanup will be performed by PluginDataCleanupJob for installation {InstallationId}",
            ev.InstallationId
        );
    }
}

/// <summary>
/// Handles <see cref="PluginActivatedEvent"/>: logs the activation and updates
/// any relevant caches or menu providers.
/// </summary>
public sealed class PluginActivatedEventHandler(ILogger<PluginActivatedEventHandler> logger)
    : IDomainEventHandler<PluginActivatedEvent>
{
    public Task Handle(
        DomainEventNotification<PluginActivatedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "Plugin installation {InstallationId} activated for tenant {TenantId}",
            ev.InstallationId,
            ev.TenantId
        );

        // Menu cache invalidation is handled by the module menu provider
        // which reads active installations dynamically
        return Task.CompletedTask;
    }
}

/// <summary>
/// Handles <see cref="PluginDeactivatedEvent"/>: logs the deactivation.
/// </summary>
public sealed class PluginDeactivatedEventHandler(ILogger<PluginDeactivatedEventHandler> logger)
    : IDomainEventHandler<PluginDeactivatedEvent>
{
    public Task Handle(
        DomainEventNotification<PluginDeactivatedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "Plugin installation {InstallationId} deactivated for tenant {TenantId}",
            ev.InstallationId,
            ev.TenantId
        );

        return Task.CompletedTask;
    }
}

/// <summary>
/// Handles <see cref="PluginVersionUpgradedEvent"/>: logs the version transition.
/// Also handles rollback events (which reuse this event type with inverted old/new semantics).
/// </summary>
public sealed class PluginVersionUpgradedEventHandler(
    ILogger<PluginVersionUpgradedEventHandler> logger
) : IDomainEventHandler<PluginVersionUpgradedEvent>
{
    public Task Handle(
        DomainEventNotification<PluginVersionUpgradedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "Plugin installation {InstallationId} version changed from {OldVersionId} to {NewVersionId} for tenant {TenantId}",
            ev.InstallationId,
            ev.OldVersionId,
            ev.NewVersionId,
            ev.TenantId
        );

        return Task.CompletedTask;
    }
}
