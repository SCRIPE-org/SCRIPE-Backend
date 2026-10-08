using Core.Application.Caching;
using Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;

/// <summary>Delete a promotion (soft delete).</summary>
/// <summary>
/// Represents the DeleteEditionPromotionCommand type.
/// </summary>
public sealed record DeleteEditionPromotionCommand(string PromotionId) : ICommand, IWebhookEmitter, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["EditionPromotion:"];

    public string WebhookEventType => "promotion.deleted";
}
