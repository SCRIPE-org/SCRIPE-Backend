using Core.Application.Localization;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CancelCustomerAccountSubscription;
using FluentValidation;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.CancelCustomerAccountSubscription;

/// <summary>
/// Validator for CancelCustomerAccountSubscriptionCommand.
/// </summary>
public sealed class CancelCustomerAccountSubscriptionCommandValidator
    : AbstractValidator<CancelCustomerAccountSubscriptionCommand>
{
    public CancelCustomerAccountSubscriptionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.Reason).MaximumLength(200).When(v => v.Reason != null);
    }
}
