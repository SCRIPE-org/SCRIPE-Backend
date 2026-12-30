using Core.Application.Localization;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;
using FluentValidation;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;

/// <summary>
/// Validator for RenewCustomerAccountSubscriptionCommand.
/// </summary>
public sealed class RenewCustomerAccountSubscriptionCommandValidator
    : AbstractValidator<RenewCustomerAccountSubscriptionCommand>
{
    public RenewCustomerAccountSubscriptionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.TenantId).NotEmpty();
    }
}
