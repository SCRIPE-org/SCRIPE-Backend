using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CancelStripeSubscription;

/// <summary>
/// Validator for CancelStripeSubscriptionCommandValidator.
/// </summary>
public sealed class CancelStripeSubscriptionCommandValidator : AbstractValidator<CancelStripeSubscriptionCommand>
{
    public CancelStripeSubscriptionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Immediately).NotNull();
        }
}
