using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Applies one explicit, auditable gross adjustment to an active provisional quote. The command
/// does not rewrite price books, tax policy, or calculated quote lines.
/// </summary>
public sealed record OverridePriceQuoteCommand(
    string PriceQuoteId,
    decimal AdjustmentAmount,
    string Reason,
    string IdempotencyKey = ""
) : ICommand<PriceQuoteOverrideResponse>, IRequireFeature, IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}
