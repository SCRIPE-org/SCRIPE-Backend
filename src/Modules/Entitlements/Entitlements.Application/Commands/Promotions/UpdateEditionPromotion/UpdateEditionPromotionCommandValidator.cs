using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.UpdateEditionPromotion;

/// <summary>
/// Validator for UpdateEditionPromotionCommandValidator.
/// </summary>
public sealed class UpdateEditionPromotionCommandValidator : AbstractValidator<UpdateEditionPromotionCommand>
{
    public UpdateEditionPromotionCommandValidator()
    {
            RuleFor(v => v.PromotionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
