using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession;

/// <summary>
/// Validator for CreateSignupCheckoutSessionCommand.
/// </summary>
public sealed class CreateSignupCheckoutSessionCommandValidator : AbstractValidator<CreateSignupCheckoutSessionCommand>
{
    public CreateSignupCheckoutSessionCommandValidator()
    {
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.BillingCycle).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Currency).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ContactEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CompanyName).MaximumLength(200).When(v => v.CompanyName != null);
    }
}
