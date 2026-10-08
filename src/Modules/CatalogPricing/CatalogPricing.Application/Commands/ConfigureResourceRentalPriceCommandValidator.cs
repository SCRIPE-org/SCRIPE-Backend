using FluentValidation;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Validator for ConfigureResourceRentalPriceCommand.
/// </summary>
public sealed class ConfigureResourceRentalPriceCommandValidator : AbstractValidator<ConfigureResourceRentalPriceCommand>
{
    public ConfigureResourceRentalPriceCommandValidator()
    {
            RuleFor(v => v.SchedulableResourceId).NotEmpty();
            RuleFor(v => v.DisplayName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CurrencyCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IdempotencyKey).NotEmpty();
    }
}
