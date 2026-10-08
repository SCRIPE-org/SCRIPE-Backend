using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlanPromotions.DeleteTenantPlanPromotion;

/// <summary>
/// Validator for DeleteTenantPlanPromotionCommand.
/// </summary>
public sealed class DeleteTenantPlanPromotionCommandValidator : AbstractValidator<DeleteTenantPlanPromotionCommand>
{
    public DeleteTenantPlanPromotionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
