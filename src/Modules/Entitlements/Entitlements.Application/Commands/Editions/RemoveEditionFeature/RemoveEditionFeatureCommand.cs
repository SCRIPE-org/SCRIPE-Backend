using Entitlements.Application.Commands.Editions.RemoveEditionFeature;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Editions.RemoveEditionFeature;

/// <summary>Remove a feature value from an edition.</summary>
/// <summary>
/// Represents the RemoveEditionFeatureCommand type.
/// </summary>
public sealed record RemoveEditionFeatureCommand(string EditionId, string FeatureId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
    public string WebhookEventType => "edition.feature_removed";
}
