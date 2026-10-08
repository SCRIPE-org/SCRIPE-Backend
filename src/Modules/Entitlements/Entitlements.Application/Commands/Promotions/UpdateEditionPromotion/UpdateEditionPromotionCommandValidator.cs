using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;

/// <summary>
/// Validator for UpdateEditionPromotionCommand.
/// </summary>
public sealed class UpdateEditionPromotionCommandValidator : AbstractValidator<UpdateEditionPromotionCommand>
{
    public UpdateEditionPromotionCommandValidator()
    {
            RuleFor(v => v.PromotionId).NotEmpty();
            RuleFor(v => v.Name).MaximumLength(200).When(v => v.Name != null);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
