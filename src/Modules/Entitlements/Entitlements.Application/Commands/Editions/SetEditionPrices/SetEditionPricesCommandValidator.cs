using FluentValidation;

namespace Entitlements.Application.Commands.Editions.SetEditionPrices;

/// <summary>
/// Validator for SetEditionPricesCommandValidator.
/// </summary>
public sealed class SetEditionPricesCommandValidator : AbstractValidator<SetEditionPricesCommand>
{
    public SetEditionPricesCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Prices).NotNull();
        }
}
