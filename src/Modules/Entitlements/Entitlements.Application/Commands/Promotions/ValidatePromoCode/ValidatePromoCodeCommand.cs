using Entitlements.Application.Commands.Promotions.ValidatePromoCode;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Promotions.ValidatePromoCode;

/// <summary>Validate a promo code for an edition (check existence, validity, limits).</summary>
/// <summary>
/// Represents the ValidatePromoCodeCommand type.
/// </summary>
public sealed record ValidatePromoCodeCommand(string EditionId, string PromoCode)
    : ICommand<PromoCodeValidationResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
