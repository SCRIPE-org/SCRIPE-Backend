using Entitlements.Application.Commands.Editions.SetEditionFeature;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Editions.SetEditionFeature;

/// <summary>Set a feature value on an edition (add or update), with optional display label and highlight overrides.</summary>
public sealed record SetEditionFeatureCommand(
    string EditionId,
    string FeatureId,
    string Value,
    string? DisplayLabelEn = null,
    string? DisplayLabelAr = null,
    bool? IsHighlight = null,
    int? HighlightOrder = null
)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
    public string WebhookEventType => "edition.feature_changed";
}
