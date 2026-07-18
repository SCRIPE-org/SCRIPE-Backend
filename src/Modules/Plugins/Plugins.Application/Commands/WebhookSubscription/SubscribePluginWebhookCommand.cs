using AstraFlow.Mediator;
using Core.Application.Common;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to register a webhook subscription for a specific event type on a plugin installation.</summary>
public sealed record SubscribePluginWebhookCommand(
    Guid InstallationId,
    Guid TenantId,
    string EventType,
    string CallbackUrl
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
