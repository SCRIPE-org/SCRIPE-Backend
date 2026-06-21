using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to register a webhook subscription for a specific event type on a plugin installation.</summary>
public sealed record SubscribePluginWebhookCommand(
    Guid InstallationId,
    Guid TenantId,
    string EventType,
    string CallbackUrl
) : ICommand<Guid>;
