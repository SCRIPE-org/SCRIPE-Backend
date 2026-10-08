using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlanPromotions.CreateTenantPlanPromotion;

/// <summary>
/// Validator for CreateTenantPlanPromotionCommandValidator.
/// </summary>
public sealed class CreateTenantPlanPromotionCommandValidator : AbstractValidator<CreateTenantPlanPromotionCommand>
{
    public CreateTenantPlanPromotionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantPlanId).MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.DiscountType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DiscountValue).NotEmpty();
            RuleFor(v => v.StartsAt).NotNull();
            RuleFor(v => v.ApplicableCycles).MaximumLength(200);
            RuleFor(v => v.IsAutoApplied).NotNull();
            RuleFor(v => v.IsStackable).NotNull();
        }
}
