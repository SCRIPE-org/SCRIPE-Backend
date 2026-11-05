using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to register a webhook subscription for a specific event type on a plugin installation.</summary>
/// <param name="CallerInstallationId">
/// The installation identity of the authenticated caller (the plugin token's own
/// installation ID, resolved server-side -- never client-supplied). Must equal
/// <paramref name="InstallationId"/>: a plugin token issued to installation A must not
/// be able to create webhook subscriptions on behalf of installation B, even within
/// the same tenant.
/// </param>
/// <summary>
/// Represents the SubscribePluginWebhookCommand type.
/// </summary>
public sealed record SubscribePluginWebhookCommand(
    Guid InstallationId,
    Guid TenantId,
    string EventType,
    string CallbackUrl,
    Guid CallerInstallationId
) : ICommand<Guid>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
