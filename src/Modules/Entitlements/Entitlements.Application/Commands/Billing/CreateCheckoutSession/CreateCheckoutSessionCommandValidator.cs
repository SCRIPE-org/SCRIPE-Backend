using Entitlements.Application.Commands.Billing.CreateCheckoutSession;
using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CreateCheckoutSession;

/// <summary>
/// Validates CreateCheckoutSessionCommand inputs.
/// </summary>
public class CreateCheckoutSessionCommandValidator : AbstractValidator<CreateCheckoutSessionCommand>
{
    public CreateCheckoutSessionCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("TenantId is required");

        RuleFor(x => x.EditionId)
            .NotEmpty().WithMessage("EditionId is required");

        RuleFor(x => x.SubscriptionType)
            .NotEmpty().WithMessage("SubscriptionType is required")
            .Must(t => t is "Monthly" or "Yearly" or "Lifetime")
            .WithMessage("SubscriptionType must be Monthly, Yearly, or Lifetime");

        RuleFor(x => x.SuccessUrl)
            .NotEmpty().WithMessage("SuccessUrl is required")
            .Must(u => Uri.IsWellFormedUriString(u, UriKind.Absolute))
            .WithMessage("SuccessUrl must be a valid absolute URL");

        RuleFor(x => x.CancelUrl)
            .NotEmpty().WithMessage("CancelUrl is required")
            .Must(u => Uri.IsWellFormedUriString(u, UriKind.Absolute))
            .WithMessage("CancelUrl must be a valid absolute URL");
    }
}
