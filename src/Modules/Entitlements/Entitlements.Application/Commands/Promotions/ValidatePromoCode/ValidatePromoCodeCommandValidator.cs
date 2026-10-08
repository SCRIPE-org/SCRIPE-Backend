using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.ValidatePromoCode;

/// <summary>
/// Validator for ValidatePromoCodeCommandValidator.
/// </summary>
public sealed class ValidatePromoCodeCommandValidator : AbstractValidator<ValidatePromoCodeCommand>
{
    public ValidatePromoCodeCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.PromoCode).NotEmpty().MaximumLength(200);
        }
}
