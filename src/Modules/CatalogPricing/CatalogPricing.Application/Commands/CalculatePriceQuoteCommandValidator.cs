using FluentValidation;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Validator for CalculatePriceQuoteCommand.
/// </summary>
public sealed class CalculatePriceQuoteCommandValidator : AbstractValidator<CalculatePriceQuoteCommand>
{
    public CalculatePriceQuoteCommandValidator()
    {
            RuleFor(v => v.OfferingId).NotEmpty();
            RuleFor(v => v.SchedulableResourceId).NotEmpty();
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}
