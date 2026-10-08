using FluentValidation;

namespace Entitlements.Application.Queries.Pricing.GetExchangeRates;

/// <summary>
/// Validator for RefreshExchangeRatesCommandValidator.
/// </summary>
public sealed class RefreshExchangeRatesCommandValidator : AbstractValidator<RefreshExchangeRatesCommand>
{
    public RefreshExchangeRatesCommandValidator()
    {
        // No properties to validate
    }
}
