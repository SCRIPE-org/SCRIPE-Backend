using FluentValidation;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Validator for CalculatePriceQuoteCommand.
/// </summary>
public sealed class CalculatePriceQuoteCommandValidator
    : AbstractValidator<CalculatePriceQuoteCommand>
{
    public CalculatePriceQuoteCommandValidator()
    {
        RuleFor(v => v.OfferingId).NotEmpty();
        RuleFor(v => v.SchedulableResourceId)
            .Must(v => v is null || !string.IsNullOrWhiteSpace(v))
            .WithMessage("SchedulableResourceId must not be empty when specified.");
        RuleFor(v => v.ContactId).NotEmpty();
        RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}
