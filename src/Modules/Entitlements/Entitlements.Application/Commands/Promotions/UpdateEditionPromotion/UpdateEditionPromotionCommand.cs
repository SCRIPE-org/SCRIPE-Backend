using Core.Application.Caching;
using Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;

/// <summary>Update a promotion.</summary>
/// <remarks>
/// Fully patch-safe against current source -- every property the handler applies is guarded
/// (<c>Name</c>/<c>Description</c> via <c>!= null</c>, <c>IsActive</c>/<c>ValidUntil</c>/
/// <c>MaxRedemptions</c> via <c>.HasValue</c>), so the precise per-property
/// <see cref="IHasRestrictableFields"/> check applies with no gap. Candidates:
/// <see cref="Name"/>, <see cref="Description"/>.
/// </remarks>
/// <summary>
/// Represents the UpdateEditionPromotionCommand type.
/// </summary>
public sealed record UpdateEditionPromotionCommand(
    string PromotionId,
    string? Name,
    string? Description,
    bool? IsActive,
    DateTime? ValidUntil,
    int? MaxRedemptions
) : ICommand, IWebhookEmitter, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["EditionPromotion:"];

    public string WebhookEventType => "promotion.updated";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "promotions" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>PromotionsController</c>
    /// (lowercased controller name minus the "Controller" suffix; no explicit
    /// <c>[Resource]</c> attribute).
    /// </summary>
    public string RestrictableResource => "promotions";
}
