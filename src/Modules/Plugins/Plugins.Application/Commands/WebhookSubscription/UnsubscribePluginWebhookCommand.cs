using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

public record UnsubscribePluginWebhookCommand(
    Guid SubscriptionId,
    Guid TenantId
) : IRequest<Result>;
