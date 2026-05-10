using Core.Application.Cqrs;

namespace Plugins.Application.Commands.PluginDataStore;

public record SubscribePluginWebhookCommand(
    Guid InstallationId,
    Guid TenantId,
    string EventType,
    string CallbackUrl
) : ICommand<Guid>;
