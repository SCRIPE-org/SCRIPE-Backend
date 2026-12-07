using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Editions.RemoveEditionFeature;
using Entitlements.Application.DTOs;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Editions.RemoveEditionFeature;

/// <summary>Remove a feature value from an edition.</summary>
/// <summary>
/// Represents the RemoveEditionFeatureCommand type.
/// </summary>
public sealed record RemoveEditionFeatureCommand(string EditionId, string FeatureId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "editions.update";

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
    public string WebhookEventType => "edition.feature_removed";
}
