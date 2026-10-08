using FluentValidation;

namespace Entitlements.Application.Commands.Editions.SetEditionPrices;

/// <summary>
/// Validator for SetEditionPricesCommand.
/// </summary>
public sealed class SetEditionPricesCommandValidator : AbstractValidator<SetEditionPricesCommand>
{
    public SetEditionPricesCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.Prices).NotNull();
    }
}
