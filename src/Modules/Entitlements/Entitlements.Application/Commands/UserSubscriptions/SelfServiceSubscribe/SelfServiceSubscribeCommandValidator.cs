using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.SelfServiceSubscribe;

/// <summary>
/// Validator for SelfServiceSubscribeCommandValidator.
/// </summary>
public sealed class SelfServiceSubscribeCommandValidator : AbstractValidator<SelfServiceSubscribeCommand>
{
    public SelfServiceSubscribeCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.UserId).NotEmpty();
            RuleFor(v => v.PlanName).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
        }
}
