using Entitlements.Application.Commands.Billing.CreatePaymentLink;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.Billing.CreatePaymentLink;

/// <summary>
/// Validates CreatePaymentLinkCommand inputs.
/// </summary>
public sealed class CreatePaymentLinkCommandValidator : AbstractValidator<CreatePaymentLinkCommand>
{
    public CreatePaymentLinkCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l.Required("TenantId"));

        RuleFor(x => x.EditionId)
            .NotEmpty()
            .WithMessage(l.Required("EditionId"));

        RuleFor(x => x.SubscriptionType)
            .NotEmpty()
            .WithMessage(l.Required("SubscriptionType"))
            .Must(t => t is "Monthly" or "Yearly" or "Lifetime")
            .WithMessage("SubscriptionType must be Monthly, Yearly, or Lifetime.");
    }
}
