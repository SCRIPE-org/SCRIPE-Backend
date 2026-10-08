using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.DeleteEditionPromotion;

/// <summary>
/// Validator for DeleteEditionPromotionCommandValidator.
/// </summary>
public sealed class DeleteEditionPromotionCommandValidator : AbstractValidator<DeleteEditionPromotionCommand>
{
    public DeleteEditionPromotionCommandValidator()
    {
            RuleFor(v => v.PromotionId).NotEmpty().MaximumLength(200);
        }
}
