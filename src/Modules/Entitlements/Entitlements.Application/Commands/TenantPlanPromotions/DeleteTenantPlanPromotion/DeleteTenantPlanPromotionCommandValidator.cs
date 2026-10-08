using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;

/// <summary>
/// Validator for DeleteTenantPlanPromotionCommandValidator.
/// </summary>
public sealed class DeleteTenantPlanPromotionCommandValidator : AbstractValidator<DeleteTenantPlanPromotionCommand>
{
    public DeleteTenantPlanPromotionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
        }
}
