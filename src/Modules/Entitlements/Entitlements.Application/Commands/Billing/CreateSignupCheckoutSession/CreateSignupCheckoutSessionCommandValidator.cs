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
        RuleFor(x => x.EditionId)
            .NotEmpty()
            .MaximumLength(512);

        RuleFor(x => x.BillingCycle)
            .NotEmpty()
            .Must(x => string.Equals(x, "Monthly", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(x, "Yearly", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(x, "Lifetime", StringComparison.OrdinalIgnoreCase))
            .WithMessage("BillingCycle must be one of: Monthly, Yearly, Lifetime.");

        RuleFor(x => x.Currency)
            .NotEmpty()
            .Length(3);

        RuleFor(x => x.ContactEmail)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(x => x.CompanyName)
            .MaximumLength(200);
    }
}
