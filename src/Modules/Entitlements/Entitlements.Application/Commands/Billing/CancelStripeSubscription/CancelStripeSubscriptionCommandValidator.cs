using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CancelStripeSubscription;

/// <summary>
/// Validator for CancelStripeSubscriptionCommand.
/// </summary>
public sealed class CancelStripeSubscriptionCommandValidator : AbstractValidator<CancelStripeSubscriptionCommand>
{
    public CancelStripeSubscriptionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
