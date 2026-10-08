using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;

/// <summary>
/// Defines utility methods and parameters for the Create Signup Checkout Session Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class CreateSignupCheckoutSessionCommandValidator
    : AbstractValidator<CreateSignupCheckoutSessionCommand>
{
    public CreateSignupCheckoutSessionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContactEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CompanyName).MaximumLength(200);
        }
}
