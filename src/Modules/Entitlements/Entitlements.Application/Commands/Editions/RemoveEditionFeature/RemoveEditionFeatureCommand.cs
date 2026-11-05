using Entitlements.Application.Commands.Editions.RemoveEditionFeature;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Editions.RemoveEditionFeature;

/// <summary>Remove a feature value from an edition.</summary>
/// <summary>
/// Represents the RemoveEditionFeatureCommand type.
/// </summary>
public sealed record RemoveEditionFeatureCommand(string EditionId, string FeatureId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
    public string WebhookEventType => "edition.feature_removed";
}
