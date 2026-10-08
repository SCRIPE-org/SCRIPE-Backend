using FluentValidation;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Validator for ConfigureResourceRentalPriceCommandValidator.
/// </summary>
public sealed class ConfigureResourceRentalPriceCommandValidator : AbstractValidator<ConfigureResourceRentalPriceCommand>
{
    public ConfigureResourceRentalPriceCommandValidator()
    {
            RuleFor(v => v.SchedulableResourceId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DisplayName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.UnitPrice).NotEmpty();
            RuleFor(v => v.EffectiveFromUtc).NotNull();
            RuleFor(v => v.TaxCategoryId).MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty().MaximumLength(200);
        }
}
