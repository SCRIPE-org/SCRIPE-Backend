using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to remove a webhook subscription by its ID.</summary>
/// <param name="CallerInstallationId">
/// The installation identity of the authenticated caller (the plugin token's own
/// installation ID, resolved server-side -- never client-supplied). Must equal the
/// subscription's own <c>PluginInstallationId</c>: a plugin token issued to installation
/// A must not be able to remove installation B's webhook subscriptions, even within
/// the same tenant.
/// </param>
/// <summary>
/// Represents the UnsubscribePluginWebhookCommand type.
/// </summary>
public sealed record UnsubscribePluginWebhookCommand(
    Guid SubscriptionId,
    Guid TenantId,
    Guid CallerInstallationId
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
