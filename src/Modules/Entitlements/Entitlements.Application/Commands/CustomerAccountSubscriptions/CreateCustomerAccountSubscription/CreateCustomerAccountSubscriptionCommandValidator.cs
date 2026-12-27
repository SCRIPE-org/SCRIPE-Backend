using Core.Application.Localization;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CreateCustomerAccountSubscription;
using FluentValidation;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.CreateCustomerAccountSubscription;

/// <summary>
/// Validator for CreateCustomerAccountSubscriptionCommand.
/// </summary>
public sealed class CreateCustomerAccountSubscriptionCommandValidator
    : AbstractValidator<CreateCustomerAccountSubscriptionCommand>
{
    public CreateCustomerAccountSubscriptionCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.CustomerAccountId).NotEmpty();
        RuleFor(v => v.TenantPlanId).NotEmpty();
        RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Notes).MaximumLength(2000).When(v => v.Notes != null);
        RuleFor(v => v.PromotionCode).MaximumLength(200).When(v => v.PromotionCode != null);
    }
}
