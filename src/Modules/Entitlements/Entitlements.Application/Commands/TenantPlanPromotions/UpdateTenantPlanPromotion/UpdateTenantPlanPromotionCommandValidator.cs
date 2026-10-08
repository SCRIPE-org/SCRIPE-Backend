using FluentValidation;

namespace Entitlements.Application.Commands.TenantPlanPromotions.UpdateTenantPlanPromotion;

/// <summary>
/// Validator for UpdateTenantPlanPromotionCommandValidator.
/// </summary>
public sealed class UpdateTenantPlanPromotionCommandValidator : AbstractValidator<UpdateTenantPlanPromotionCommand>
{
    public UpdateTenantPlanPromotionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantPlanId).MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.DiscountType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DiscountValue).NotEmpty();
            RuleFor(v => v.StartsAt).NotNull();
            RuleFor(v => v.IsActive).NotNull();
            RuleFor(v => v.ApplicableCycles).MaximumLength(200);
            RuleFor(v => v.IsAutoApplied).NotNull();
            RuleFor(v => v.IsStackable).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
