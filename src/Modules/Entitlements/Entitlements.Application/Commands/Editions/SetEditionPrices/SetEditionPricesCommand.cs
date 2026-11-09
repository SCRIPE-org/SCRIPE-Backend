using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Editions.SetEditionPrices;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Editions.SetEditionPrices;

/// <summary>Batch set prices for an edition (upserts all, removes unmentioned).</summary>
/// <remarks>
/// Full-replace surface (delete-then-reinsert every <c>EditionPrice</c> row for the edition) --
/// prices are keyed by currency/tier, not by a per-property name, so no individual property maps
/// to "the price" and the precise <see cref="IHasRestrictableFields"/> per-property check cannot
/// apply here. Implements <see cref="IBlanketRestrictedWrite"/> instead: per
/// <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> Â§4b/Â§10 and
/// <c>SCRIPE_FieldLevelSecurity_Write_Path_Implementation_Plan_2026-08-27.md</c> Â§4, any FLS
/// restriction configured on the resolved resource refuses the entire write -- this is a
/// full-replace-with-omission-clears shape, the same class of risk as
/// <c>SaveEntityCustomFieldValuesCommandHandler</c> but for pricing. The resource key is
/// "editions" -- <c>EditionsController</c> carries no <c>[Resource]</c> attribute, so it resolves
/// via the fallback (lowercased controller name minus the "Controller" suffix), matching
/// <see cref="Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>'s
/// resource derivation for every other endpoint on this controller.
/// </remarks>
/// <summary>
/// Represents the SetEditionPricesCommand type.
/// </summary>
public sealed record SetEditionPricesCommand(string EditionId, List<EditionPriceEntry> Prices)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IBlanketRestrictedWrite,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["EditionPrices:"];
    public string WebhookEventType => "edition.pricing_changed";
    public string RestrictableResource => "editions";
}
