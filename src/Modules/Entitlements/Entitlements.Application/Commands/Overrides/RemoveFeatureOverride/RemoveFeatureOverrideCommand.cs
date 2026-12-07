using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Overrides.RemoveFeatureOverride;

/// <summary>Remove a feature override for a tenant.</summary>
/// <summary>
/// Represents the RemoveFeatureOverrideCommand type.
/// </summary>
public sealed record RemoveFeatureOverrideCommand(string TenantId, string FeatureId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "features.override";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "tenant_feature.override_removed";
}
