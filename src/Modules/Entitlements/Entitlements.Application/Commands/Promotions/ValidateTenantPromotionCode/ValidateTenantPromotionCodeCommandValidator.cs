using FluentValidation;

namespace Entitlements.Application.Commands.Promotions.ValidateTenantPromotionCode;

/// <summary>
/// Validator for ValidateTenantPromotionCodeCommand.
/// </summary>
public sealed class ValidateTenantPromotionCodeCommandValidator
    : AbstractValidator<ValidateTenantPromotionCodeCommand>
{
    public ValidateTenantPromotionCodeCommandValidator()
    {
        RuleFor(v => v)
            .Must(v =>
                !string.IsNullOrWhiteSpace(v.TenantId) || !string.IsNullOrWhiteSpace(v.TenantCode)
            )
            .WithMessage("Either TenantId or TenantCode must be provided.");
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}
