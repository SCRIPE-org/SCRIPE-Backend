using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;

namespace Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;

/// <summary>Delete a promotion (soft delete).</summary>
/// <summary>
/// Represents the DeleteEditionPromotionCommand type.
/// </summary>
public sealed record DeleteEditionPromotionCommand(string PromotionId)
    : ICommand,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["EditionPromotion:"];

    public string WebhookEventType => "promotion.deleted";
}
