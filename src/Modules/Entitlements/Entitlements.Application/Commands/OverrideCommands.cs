using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands;

/// <summary>Set (add or update) a feature override for a tenant.</summary>
public sealed record SetFeatureOverrideCommand(
    string TenantId,
    string FeatureId,
    string Value,
    string? Reason
) : IRequest<Result<string>>, IInvalidatesCache, IRequireFeature, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string RequiredFeatureName => "Entitlements.TenantOverrides.Enabled";
    public string WebhookEventType => "tenant_feature.overridden";
}

/// <summary>Remove a feature override for a tenant.</summary>
public sealed record RemoveFeatureOverrideCommand(string TenantId, string FeatureId)
    : IRequest<Result>,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "tenant_feature.override_removed";
}
