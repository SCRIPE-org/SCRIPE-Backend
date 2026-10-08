using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;

/// <summary>
/// Validator for ValidateTenantPromotionCodeCommandValidator.
/// </summary>
public sealed class ValidateTenantPromotionCodeCommandValidator : AbstractValidator<ValidateTenantPromotionCodeCommand>
{
    public ValidateTenantPromotionCodeCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantPlanId).MaximumLength(200);
        }
}
