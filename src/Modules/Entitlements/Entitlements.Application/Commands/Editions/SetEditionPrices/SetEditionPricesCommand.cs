using Entitlements.Application.Commands.Editions.SetEditionPrices;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Editions.SetEditionPrices;

/// <summary>Batch set prices for an edition (upserts all, removes unmentioned).</summary>
public sealed record SetEditionPricesCommand(string EditionId, List<EditionPriceEntry> Prices)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["EditionPrices:"];
    public string WebhookEventType => "edition.pricing_changed";
}
