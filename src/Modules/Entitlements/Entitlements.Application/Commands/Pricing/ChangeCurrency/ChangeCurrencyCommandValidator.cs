using FluentValidation;

namespace Entitlements.Application.Commands.Pricing.ChangeCurrency;

/// <summary>
/// Validator for ChangeCurrencyCommandValidator.
/// </summary>
public sealed class ChangeCurrencyCommandValidator : AbstractValidator<ChangeCurrencyCommand>
{
    public ChangeCurrencyCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewCurrency).NotNull();
        }
}
