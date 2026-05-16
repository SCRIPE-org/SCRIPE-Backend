using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

public record SubscribePluginWebhookCommand(
    Guid InstallationId,
    Guid TenantId,
    string EventType,
    string CallbackUrl
) : IRequest<Result<Guid>>;
