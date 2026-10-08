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
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EditionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.SubscriptionType).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Currency).MaximumLength(200);
            RuleFor(v => v.PromoCode).MaximumLength(200);
            RuleFor(v => v.SuccessUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.CancelUrl).NotEmpty().MaximumLength(200);
            RuleFor(v => v.true).NotNull();
            RuleFor(v => v.false).NotNull();
            RuleFor(v => v.set).NotNull();
            RuleFor(v => v.QR).NotNull();
        }
}
