using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;

/// <summary>
/// Validator for CreateTenantPlanPromotionCommand.
/// </summary>
public sealed class CreateTenantPlanPromotionCommandValidator : AbstractValidator<CreateTenantPlanPromotionCommand>
{
    public CreateTenantPlanPromotionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
            RuleFor(v => v.DiscountType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ApplicableCycles).MaximumLength(200).When(v => v.ApplicableCycles != null);
    }
}
