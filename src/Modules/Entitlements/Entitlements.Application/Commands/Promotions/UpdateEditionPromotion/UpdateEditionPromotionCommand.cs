using Core.Application.Caching;
using Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;

/// <summary>Update a promotion.</summary>
public sealed record UpdateEditionPromotionCommand(
    string PromotionId,
    string? Name,
    string? Description,
    bool? IsActive,
    DateTime? ValidUntil,
    int? MaxRedemptions
) : ICommand, IWebhookEmitter, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["EditionPromotion:"];

    public string WebhookEventType => "promotion.updated";
}
