using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.ValidatePromoCode;

/// <summary>
/// Validator for ValidatePromoCodeCommand.
/// </summary>
public sealed class ValidatePromoCodeCommandValidator : AbstractValidator<ValidatePromoCodeCommand>
{
    public ValidatePromoCodeCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.PromoCode).NotEmpty().MaximumLength(200);
    }
}
