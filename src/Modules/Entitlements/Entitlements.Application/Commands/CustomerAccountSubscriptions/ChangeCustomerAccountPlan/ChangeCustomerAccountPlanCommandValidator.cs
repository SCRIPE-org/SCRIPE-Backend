using FluentValidation;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.ChangeCustomerAccountPlan;

/// <summary>
/// Validator for ChangeCustomerAccountPlanCommand.
/// </summary>
public sealed class ChangeCustomerAccountPlanCommandValidator : AbstractValidator<ChangeCustomerAccountPlanCommand>
{
    public ChangeCustomerAccountPlanCommandValidator()
    {
        RuleFor(v => v.CurrentSubscriptionId).NotEmpty();
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.NewTenantPlanId).NotEmpty();
        RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}
