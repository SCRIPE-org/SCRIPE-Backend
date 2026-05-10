using Core.Application.Cqrs;

namespace Plugins.Application.Commands.PluginDataStore;

public record UnsubscribePluginWebhookCommand(
    Guid SubscriptionId,
    Guid TenantId
) : ICommand;
