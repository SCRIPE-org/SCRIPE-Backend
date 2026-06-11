using Entitlements.Application.Commands.Overrides.SetFeatureOverride;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Overrides.SetFeatureOverride;

/// <summary>Set (add or update) a feature override for a tenant.</summary>
public sealed record SetFeatureOverrideCommand(
    string TenantId,
    string FeatureId,
    string Value,
    string? Reason
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string RequiredFeatureName => "Entitlements.TenantOverrides.Enabled";
    public string WebhookEventType => "tenant_feature.overridden";
}
