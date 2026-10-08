using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.ChangeUserPlan;

/// <summary>
/// Validator for ChangeUserPlanCommandValidator.
/// </summary>
public sealed class ChangeUserPlanCommandValidator : AbstractValidator<ChangeUserPlanCommand>
{
    public ChangeUserPlanCommandValidator()
    {
            RuleFor(v => v.CurrentSubscriptionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewTenantPlanId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
        }
}
