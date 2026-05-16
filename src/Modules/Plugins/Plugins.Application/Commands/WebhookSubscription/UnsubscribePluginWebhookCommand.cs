using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to remove a webhook subscription by its ID.</summary>
public record UnsubscribePluginWebhookCommand(
    Guid SubscriptionId,
    Guid TenantId
) : IRequest<Result>;
