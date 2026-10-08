using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.CreateEditionPromotion;

/// <summary>
/// Validator for CreateEditionPromotionCommand.
/// </summary>
public sealed class CreateEditionPromotionCommandValidator : AbstractValidator<CreateEditionPromotionCommand>
{
    public CreateEditionPromotionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.Type).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DiscountCurrency).MaximumLength(200).When(v => v.DiscountCurrency != null);
            RuleFor(v => v.DurationType).MaximumLength(200).When(v => v.DurationType != null);
            RuleFor(v => v.ApplicableCycle).MaximumLength(200).When(v => v.ApplicableCycle != null);
            RuleFor(v => v.PromoCode).MaximumLength(200).When(v => v.PromoCode != null);
    }
}
