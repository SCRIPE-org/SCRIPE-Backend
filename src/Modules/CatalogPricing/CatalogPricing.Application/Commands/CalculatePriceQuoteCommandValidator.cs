using FluentValidation;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Validator for CalculatePriceQuoteCommandValidator.
/// </summary>
public sealed class CalculatePriceQuoteCommandValidator : AbstractValidator<CalculatePriceQuoteCommand>
{
    public CalculatePriceQuoteCommandValidator()
    {
            RuleFor(v => v.OfferingId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SchedulableResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PartyId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Quantity).NotEmpty();
            RuleFor(v => v.RequestedStartUtc).NotNull();
            RuleFor(v => v.RequestedEndUtc).NotNull();
            RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExpiresAtUtc).NotNull();
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
        }
}
