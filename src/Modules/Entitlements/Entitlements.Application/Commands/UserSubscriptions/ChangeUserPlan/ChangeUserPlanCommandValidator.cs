using FluentValidation;

namespace Entitlements.Application.Commands.UserSubscriptions.ChangeUserPlan;

/// <summary>
/// Validator for ChangeUserPlanCommand.
/// </summary>
public sealed class ChangeUserPlanCommandValidator : AbstractValidator<ChangeUserPlanCommand>
{
    public ChangeUserPlanCommandValidator()
    {
            RuleFor(v => v.CurrentSubscriptionId).NotEmpty();
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.NewTenantPlanId).NotEmpty();
            RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}
