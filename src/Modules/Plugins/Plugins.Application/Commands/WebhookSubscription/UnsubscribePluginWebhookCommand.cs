using Core.Application.Common;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to remove a webhook subscription by its ID.</summary>
public sealed record UnsubscribePluginWebhookCommand(
    Guid SubscriptionId,
    Guid TenantId
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
