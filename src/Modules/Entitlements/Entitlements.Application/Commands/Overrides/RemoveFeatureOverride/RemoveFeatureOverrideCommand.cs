using Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;

/// <summary>Remove a feature override for a tenant.</summary>
/// <summary>
/// Represents the RemoveFeatureOverrideCommand type.
/// </summary>
public sealed record RemoveFeatureOverrideCommand(string TenantId, string FeatureId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "tenant_feature.override_removed";
}
