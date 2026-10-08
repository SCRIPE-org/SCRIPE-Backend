using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;

/// <summary>
/// Validator for ValidateTenantPromotionCodeCommand.
/// </summary>
public sealed class ValidateTenantPromotionCodeCommandValidator : AbstractValidator<ValidateTenantPromotionCodeCommand>
{
    public ValidateTenantPromotionCodeCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}
