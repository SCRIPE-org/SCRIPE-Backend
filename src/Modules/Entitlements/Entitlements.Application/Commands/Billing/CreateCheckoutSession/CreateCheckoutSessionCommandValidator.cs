using Entitlements.Application.Commands.Billing.CreateCheckoutSession;
using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CreateCheckoutSession;

/// <summary>
/// Validator for CreateCheckoutSessionCommand.
/// </summary>
public sealed class CreateCheckoutSessionCommandValidator : AbstractValidator<CreateCheckoutSessionCommand>
{
    public CreateCheckoutSessionCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.EditionId).NotEmpty();
            RuleFor(v => v.SubscriptionType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Currency).MaximumLength(200).When(v => v.Currency != null);
            RuleFor(v => v.PromoCode).MaximumLength(200).When(v => v.PromoCode != null);
            RuleFor(v => v.SuccessUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CancelUrl).NotEmpty().MaximumLength(200);
    }
}
