using FluentValidation;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Validator for OverridePriceQuoteCommand.
/// </summary>
public sealed class OverridePriceQuoteCommandValidator : AbstractValidator<OverridePriceQuoteCommand>
{
    public OverridePriceQuoteCommandValidator()
    {
            RuleFor(v => v.PriceQuoteId).NotEmpty();
            RuleFor(v => v.Reason).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}
