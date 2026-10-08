using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.CreateEditionPromotion;

/// <summary>
/// Validator for CreateEditionPromotionCommandValidator.
/// </summary>
public sealed class CreateEditionPromotionCommandValidator : AbstractValidator<CreateEditionPromotionCommand>
{
    public CreateEditionPromotionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.Type).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DiscountValue).NotEmpty();
            RuleFor(v => v.DiscountCurrency).MaximumLength(200);
            RuleFor(v => v.DurationType).MaximumLength(200);
            RuleFor(v => v.DurationDays).NotEmpty();
            RuleFor(v => v.ApplicableCycle).MaximumLength(200);
            RuleFor(v => v."Monthly").NotNull();
            RuleFor(v => v.PromoCode).MaximumLength(200);
            RuleFor(v => v.RequiresCode).NotNull();
            RuleFor(v => v.FirstTimeOnly).NotNull();
        }
}
